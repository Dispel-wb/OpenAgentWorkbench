"""Generate bundled UI resources. Network access is used only by this build tool.

Only fixed source-code phrases are submitted; never read runtime databases,
credentials, user prompts or model replies. Published apps use the resulting JS
resource offline. The public translation endpoint can change or throttle; cached
results are written after each batch so an interrupted build can resume.
"""
import concurrent.futures
from collections import Counter
import json
import re
import sys
import time
import urllib.parse
import urllib.request
from pathlib import Path
from opencc import OpenCC

ROOT = Path(__file__).resolve().parent.parent
CACHE = ROOT / 'build' / 'locale-cache-v2'
OUTPUT = ROOT / 'static' / 'modules' / 'locale-packs.js'
TARGETS = {'ar': 'ar', 'de': 'de', 'en': 'en', 'es': 'es', 'fr': 'fr',
           'ja': 'ja', 'ko': 'ko', 'pt': 'pt', 'ru': 'ru'}
SOURCE = sorted({item['text'] for item in json.loads(
    (ROOT / 'build' / 'locale-inventory.json').read_text(encoding='utf-8'))})
SOURCE = sorted(set(SOURCE) | set(json.loads((ROOT / 'tools' / 'locale-overrides.json').read_text(encoding='utf-8'))))
SLOT = re.compile(r'\{\s*(\d+)\s*\}')
TOKEN = re.compile(r'__UI_(SLOT|TERM)_(\d+)__', re.I)
TERMS = re.compile(r'(?<![A-Za-z0-9_])(?:Claude Code|Claude|Codex|DSHarness|MCP|WebView2|DPAPI|SHA-256|Sigstore|Authenticode|OpenAI|Anthropic|previous\.exe|stream-json|--[a-z]+(?:-[a-z]+)*)(?![A-Za-z0-9_])', re.I)


def term_counts(value):
    return Counter(match[0].lower() for match in TERMS.finditer(value))


def terms_preserved(source, translation):
    # A filename such as 启动Claude中文.cmd can become StartClaudeChinese.cmd;
    # the product identifier is still present even without an ASCII boundary.
    return all(translation.lower().count(term) >= count
               for term, count in term_counts(source).items())


def write_json(path, value):
    temporary = path.with_suffix('.tmp')
    temporary.write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    temporary.replace(path)


def request_batch(batch, target):
    protected, term_values = [], []
    for source in batch:
        values = []
        def protect_term(match):
            values.append(match[0])
            return '__UI_TERM_' + str(len(values) - 1) + '__'
        protected.append(TERMS.sub(protect_term, SLOT.sub(lambda match: '__UI_SLOT_' + match[1] + '__', source)))
        term_values.append(values)
    query = urllib.parse.urlencode({'client': 'gtx', 'sl': 'zh-CN', 'tl': target,
                                   'dt': 't', 'q': '\n'.join(protected)})
    url = 'https://translate.googleapis.com/translate_a/single?' + query
    for attempt in range(4):
        try:
            with urllib.request.urlopen(url, timeout=25) as response:
                result = json.load(response)
            translated = ''.join(part[0] or '' for part in result[0])
            lines = translated.split('\n')
            if len(lines) != len(batch):
                if len(batch) == 1:
                    lines = [translated]
                else:
                    return [request_batch([source], target)[0] for source in batch]
            lines = [TOKEN.sub(lambda match: '__UI_' + match[1].upper() + '_' + match[2] + '__', line.strip()) for line in lines]
            for index, (source, translation) in enumerate(zip(batch, lines)):
                if not translation:
                    raise ValueError('Empty translation')
                if Counter(TOKEN.findall(protected[index])) != Counter(TOKEN.findall(translation)):
                    # Some engines omit a counter token as if it were ordinary
                    # prose. In that case translate only the fixed segments;
                    # interpolation values must never be removed or rewritten.
                    parts = re.split(r'(__UI_(?:SLOT|TERM)_\d+__)', protected[index])
                    output = []
                    for offset, part in enumerate(parts):
                        if offset % 2:
                            output.append(part)
                        elif re.search(r'[\u3400-\u9fff]', part):
                            space = re.match(r'^(\s*)([\s\S]*?)(\s*)$', part)
                            output.append(space[1] + request_batch([space[2]], target)[0] + space[3])
                        else:
                            output.append(part)
                    translation = ''.join(output)
                lines[index] = TOKEN.sub(lambda match: '{' + match[2] + '}' if match[1] == 'SLOT' else term_values[index][int(match[2])], translation)
            return lines
        except Exception:
            if attempt == 3:
                raise
            time.sleep(2 ** attempt)


def generate(code):
    path = CACHE / (code + '.json')
    done = json.loads(path.read_text(encoding='utf-8')) if path.exists() else {}
    done = {source: translation for source, translation in done.items()
            if terms_preserved(source, translation)}
    remaining = [source for source in SOURCE if source not in done]
    batches = []
    batch = []
    size = 0
    for source in remaining:
        if batch and (len(batch) >= 25 or size + len(source) > 850):
            batches.append(batch)
            batch, size = [], 0
        batch.append(source)
        size += len(source) + 1
    if batch:
        batches.append(batch)
    for batch in batches:
        done.update(zip(batch, request_batch(batch, TARGETS[code])))
        write_json(path, done)
        print(f'{code}: {len(done)}/{len(SOURCE)}', flush=True)
    return code


def main():
    CACHE.mkdir(parents=True, exist_ok=True)
    chosen = sys.argv[1:] or list(TARGETS)
    if any(code not in TARGETS for code in chosen):
        raise ValueError('Unknown locale')
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
        for future in concurrent.futures.as_completed([pool.submit(generate, code) for code in chosen]):
            future.result()
    packs = {code: json.loads((CACHE / (code + '.json')).read_text(encoding='utf-8'))
             for code in TARGETS}
    # Build caches may contain phrases removed from current sources. Never let
    # those stale keys make locale inventories diverge from the generated CJK pack.
    packs = {code: {source: translation for source, translation in pack.items() if source in SOURCE}
             for code, pack in packs.items()}
    converter = OpenCC('s2t')
    packs['zh-TW'] = {source: converter.convert(source) for source in SOURCE}
    overrides = json.loads((ROOT / 'tools' / 'locale-overrides.json').read_text(encoding='utf-8'))
    for source, translations in overrides.items():
        for code, translation in translations.items():
            packs[code][source] = translation
        packs['zh-TW'][source] = converter.convert(source)
    for code, pack in packs.items():
        missing = set(SOURCE) - set(pack)
        if missing:
            raise ValueError(f'{code}: {len(missing)} missing phrases')
        for source, translation in pack.items():
            if sorted(SLOT.findall(source)) != sorted(SLOT.findall(translation)):
                raise ValueError(f'{code}: changed interpolation slots: {source}')
            if not terms_preserved(source, translation):
                raise ValueError(f'{code}: changed technical identifier: {source}')
    temporary = OUTPUT.with_suffix('.tmp')
    temporary.write_text('// Generated interface translations; source language: zh-CN.\n'
                         + 'window.WorkbenchLocalePacks='
                         + json.dumps(packs, ensure_ascii=False, separators=(',', ':')) + ';\n', encoding='utf-8')
    temporary.replace(OUTPUT)
    print('Wrote offline resource: ' + str({code: len(pack) for code, pack in packs.items()}), flush=True)


if __name__ == '__main__':
    main()
