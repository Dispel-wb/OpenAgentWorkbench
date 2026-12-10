// Stable BCP 47 order; the six UN languages are included alongside the requested locales.
(function(){
  const languages=[
    ['ar','العربية'],['de','Deutsch'],['en','English'],['es','Español'],
    ['fr','Français'],['ja','日本語'],['ko','한국어'],['pt','Português'],
    ['ru','Русский'],['zh-CN','简体中文'],['zh-TW','繁體中文']
  ];
  const strings={
    'zh-CN':{language:'语言',appearance:'外观与 Agent',workspace:'工作区',api:'API 设置',archive:'已归档聊天',settings:'设置',newTask:'新建任务',tasks:'任务',schedules:'定时任务',plugins:'插件',search:'搜索与命令',menu:'工作台菜单',runCenter:'运行中心',extensions:'扩展与 Agent',health:'诊断与健康',send:'发送',stop:'停止',pause:'暂停',resume:'继续',queue:'加入队列',theme:'主题',system:'跟随系统',dark:'深色',light:'浅色',skin:'Agent 皮肤',langHint:'选择界面语言；括号内为该语言的自称。',appearanceTitle:'外观与 Agent 皮肤',settingsHint:'管理工作区、外观、API 与聊天归档。'},
    'zh-TW':{language:'語言',appearance:'外觀與 Agent',workspace:'工作區',api:'API 設定',archive:'已封存聊天',settings:'設定',newTask:'新增任務',tasks:'任務',schedules:'排程任務',plugins:'外掛',search:'搜尋與命令',menu:'工作台選單',runCenter:'執行中心',extensions:'擴充與 Agent',health:'診斷與健康',send:'傳送',stop:'停止',pause:'暫停',resume:'繼續',queue:'加入佇列',theme:'主題',system:'跟隨系統',dark:'深色',light:'淺色',skin:'Agent 外觀',langHint:'選擇介面語言；括號內為該語言的自稱。',appearanceTitle:'外觀與 Agent 外觀',settingsHint:'管理工作區、外觀、API 與聊天封存。'},
    en:{language:'Language',appearance:'Appearance & Agent',workspace:'Workspace',api:'API settings',archive:'Archived chats',settings:'Settings',newTask:'New task',tasks:'Tasks',schedules:'Scheduled tasks',plugins:'Plugins',search:'Search & commands',menu:'Workbench menu',runCenter:'Run center',extensions:'Extensions & Agent',health:'Diagnostics & health',send:'Send',stop:'Stop',pause:'Pause',resume:'Resume',queue:'Queue',theme:'Theme',system:'System',dark:'Dark',light:'Light',skin:'Agent skin',langHint:'Choose the interface language; names in parentheses are native names.',appearanceTitle:'Appearance & Agent skin',settingsHint:'Manage workspaces, appearance, APIs, and archived chats.'},
    ar:{language:'اللغة',appearance:'المظهر والوكيل',workspace:'مساحة العمل',api:'إعدادات API',archive:'المحادثات المؤرشفة',settings:'الإعدادات',newTask:'مهمة جديدة',tasks:'المهام',schedules:'المهام المجدولة',plugins:'الإضافات',search:'البحث والأوامر',menu:'قائمة المنضدة',runCenter:'مركز التشغيل',extensions:'الإضافات والوكيل',health:'التشخيص والصحة',send:'إرسال',stop:'إيقاف',pause:'إيقاف مؤقت',resume:'متابعة',queue:'إضافة إلى الطابور',theme:'السمة',system:'حسب النظام',dark:'داكن',light:'فاتح',skin:'مظهر الوكيل',langHint:'اختر لغة الواجهة؛ الاسم بين قوسين هو اسم اللغة الأصلي.',appearanceTitle:'المظهر والوكيل',settingsHint:'إدارة مساحات العمل والمظهر وواجهات API والمحادثات المؤرشفة.'},
    de:{language:'Sprache',appearance:'Darstellung & Agent',workspace:'Arbeitsbereich',api:'API-Einstellungen',archive:'Archivierte Chats',settings:'Einstellungen',newTask:'Neue Aufgabe',tasks:'Aufgaben',schedules:'Geplante Aufgaben',plugins:'Plugins',search:'Suche & Befehle',menu:'Workbench-Menü',runCenter:'Ausführungen',extensions:'Erweiterungen & Agent',health:'Diagnose & Status',send:'Senden',stop:'Stoppen',pause:'Pausieren',resume:'Fortsetzen',queue:'Einreihen',theme:'Design',system:'System',dark:'Dunkel',light:'Hell',skin:'Agent-Design',langHint:'Oberflächensprache wählen; in Klammern steht der Eigenname.',appearanceTitle:'Darstellung & Agent-Design',settingsHint:'Arbeitsbereiche, Darstellung, APIs und archivierte Chats verwalten.'},
    es:{language:'Idioma',appearance:'Apariencia y agente',workspace:'Espacio de trabajo',api:'Configuración de API',archive:'Chats archivados',settings:'Configuración',newTask:'Nueva tarea',tasks:'Tareas',schedules:'Tareas programadas',plugins:'Complementos',search:'Buscar y comandos',menu:'Menú del entorno',runCenter:'Centro de ejecución',extensions:'Extensiones y agente',health:'Diagnóstico y estado',send:'Enviar',stop:'Detener',pause:'Pausar',resume:'Continuar',queue:'Añadir a la cola',theme:'Tema',system:'Sistema',dark:'Oscuro',light:'Claro',skin:'Aspecto del agente',langHint:'Elige el idioma de la interfaz; entre paréntesis figura su nombre nativo.',appearanceTitle:'Apariencia y aspecto del agente',settingsHint:'Administra espacios de trabajo, apariencia, API y chats archivados.'},
    fr:{language:'Langue',appearance:'Apparence et agent',workspace:'Espace de travail',api:'Paramètres API',archive:'Conversations archivées',settings:'Paramètres',newTask:'Nouvelle tâche',tasks:'Tâches',schedules:'Tâches planifiées',plugins:'Extensions',search:'Recherche et commandes',menu:'Menu de l’atelier',runCenter:'Centre d’exécution',extensions:'Extensions et agent',health:'Diagnostic et état',send:'Envoyer',stop:'Arrêter',pause:'Pause',resume:'Reprendre',queue:'Mettre en file',theme:'Thème',system:'Système',dark:'Sombre',light:'Clair',skin:'Style de l’agent',langHint:'Choisissez la langue de l’interface ; le nom natif figure entre parenthèses.',appearanceTitle:'Apparence et style de l’agent',settingsHint:'Gérer les espaces de travail, l’apparence, les API et les conversations archivées.'},
    ja:{language:'言語',appearance:'外観と Agent',workspace:'ワークスペース',api:'API 設定',archive:'アーカイブ済みチャット',settings:'設定',newTask:'新しいタスク',tasks:'タスク',schedules:'スケジュール済みタスク',plugins:'プラグイン',search:'検索とコマンド',menu:'ワークベンチメニュー',runCenter:'実行センター',extensions:'拡張機能と Agent',health:'診断と状態',send:'送信',stop:'停止',pause:'一時停止',resume:'再開',queue:'キューに追加',theme:'テーマ',system:'システムに従う',dark:'ダーク',light:'ライト',skin:'Agent スキン',langHint:'表示言語を選択します。括弧内はその言語での名称です。',appearanceTitle:'外観と Agent スキン',settingsHint:'ワークスペース、外観、API、アーカイブを管理します。'},
    ko:{language:'언어',appearance:'모양 및 Agent',workspace:'작업 공간',api:'API 설정',archive:'보관된 대화',settings:'설정',newTask:'새 작업',tasks:'작업',schedules:'예약 작업',plugins:'플러그인',search:'검색 및 명령',menu:'워크벤치 메뉴',runCenter:'실행 센터',extensions:'확장 및 Agent',health:'진단 및 상태',send:'보내기',stop:'중지',pause:'일시 중지',resume:'계속',queue:'대기열에 추가',theme:'테마',system:'시스템 설정',dark:'어둡게',light:'밝게',skin:'Agent 스킨',langHint:'인터페이스 언어를 선택하세요. 괄호 안은 해당 언어의 고유 명칭입니다.',appearanceTitle:'모양 및 Agent 스킨',settingsHint:'작업 공간, 모양, API 및 보관된 대화를 관리합니다.'},
    pt:{language:'Idioma',appearance:'Aparência e agente',workspace:'Espaço de trabalho',api:'Configurações da API',archive:'Conversas arquivadas',settings:'Configurações',newTask:'Nova tarefa',tasks:'Tarefas',schedules:'Tarefas agendadas',plugins:'Plugins',search:'Busca e comandos',menu:'Menu da bancada',runCenter:'Central de execução',extensions:'Extensões e agente',health:'Diagnóstico e estado',send:'Enviar',stop:'Parar',pause:'Pausar',resume:'Continuar',queue:'Adicionar à fila',theme:'Tema',system:'Sistema',dark:'Escuro',light:'Claro',skin:'Visual do agente',langHint:'Escolha o idioma da interface; entre parênteses aparece o nome nativo.',appearanceTitle:'Aparência e visual do agente',settingsHint:'Gerencie espaços de trabalho, aparência, APIs e conversas arquivadas.'},
    ru:{language:'Язык',appearance:'Оформление и агент',workspace:'Рабочая область',api:'Настройки API',archive:'Архив чатов',settings:'Настройки',newTask:'Новая задача',tasks:'Задачи',schedules:'Задачи по расписанию',plugins:'Плагины',search:'Поиск и команды',menu:'Меню среды',runCenter:'Центр выполнения',extensions:'Расширения и агент',health:'Диагностика и состояние',send:'Отправить',stop:'Остановить',pause:'Приостановить',resume:'Продолжить',queue:'Добавить в очередь',theme:'Тема',system:'Системная',dark:'Тёмная',light:'Светлая',skin:'Оформление агента',langHint:'Выберите язык интерфейса; в скобках указано самоназвание языка.',appearanceTitle:'Оформление и агент',settingsHint:'Управление рабочими областями, оформлением, API и архивом чатов.'}
  };
  const languageSaveError={ar:'تعذر حفظ لغة الواجهة: ',de:'Oberflächensprache konnte nicht gespeichert werden: ',en:'Could not save interface language: ',es:'No se pudo guardar el idioma de la interfaz: ',fr:'Impossible d’enregistrer la langue de l’interface : ',ja:'表示言語を保存できませんでした: ',ko:'인터페이스 언어를 저장하지 못했습니다: ',pt:'Não foi possível salvar o idioma da interface: ',ru:'Не удалось сохранить язык интерфейса: ','zh-CN':'保存界面语言失败：','zh-TW':'儲存介面語言失敗：'};
  for(const [code,value] of Object.entries(languageSaveError))strings[code].languageSaveError=value;
  const close={ar:'إغلاق',de:'Schließen',en:'Close',es:'Cerrar',fr:'Fermer',ja:'閉じる',ko:'닫기',pt:'Fechar',ru:'Закрыть','zh-CN':'关闭','zh-TW':'關閉'};
  const returnWorkbench={ar:'العودة إلى مساحة العمل',de:'Zurück zur Workbench',en:'Back to workbench',es:'Volver al espacio de trabajo',fr:'Retour à l’atelier',ja:'ワークベンチに戻る',ko:'워크벤치로 돌아가기',pt:'Voltar à bancada',ru:'Вернуться в рабочую среду','zh-CN':'返回工作台','zh-TW':'返回工作台'};
  for(const [code,value] of Object.entries(close)){strings[code].close=value;strings[code].returnWorkbench=returnWorkbench[code];}
  const dynamicUi={
    ar:['الحالي','سجل محادثة','لم يتم التحقق من التحديثات بعد','إصدار غير معروف'],
    de:['Aktuell','Transkripte','Noch nicht nach Updates gesucht','Unbekannte Version'],
    en:['Current','transcripts','Updates not checked yet','Unknown version'],
    es:['Actual','transcripciones','Aún no se han buscado actualizaciones','Versión desconocida'],
    fr:['Actuel','transcriptions','Mises à jour non vérifiées','Version inconnue'],
    ja:['現在','件の会話記録','更新はまだ確認されていません','不明なバージョン'],
    ko:['현재','대화 기록','아직 업데이트를 확인하지 않음','알 수 없는 버전'],
    pt:['Atual','transcrições','Atualizações ainda não verificadas','Versão desconhecida'],
    ru:['Текущий','расшифровки','Обновления ещё не проверялись','Неизвестная версия'],
    'zh-CN':['当前','个 transcript','尚未检查更新','未知版本'],
    'zh-TW':['目前','份對話記錄','尚未檢查更新','未知版本']
  };
  for(const [code,values] of Object.entries(dynamicUi))[strings[code].current,strings[code].transcripts,strings[code].notChecked,strings[code].unknownVersion]=values;
  const catalogUi={
    ar:['عناصر','عرض الكل','متاح','مفعّل','مخزن محليًا','جاهز'],
    de:['Einträge','Alle anzeigen','Verfügbar','Aktiviert','Lokal zwischengespeichert','Bereit'],
    en:['items','View all','Available','Enabled','Cached locally','Ready'],
    es:['elementos','Ver todos','Disponible','Activado','En caché local','Listo'],
    fr:['éléments','Tout afficher','Disponible','Activé','En cache local','Prêt'],
    ja:['件','すべて表示','利用可能','有効','ローカルキャッシュ','準備完了'],
    ko:['개','모두 보기','사용 가능','활성화됨','로컬 캐시됨','준비됨'],
    pt:['itens','Ver todos','Disponível','Ativado','Em cache local','Pronto'],
    ru:['элементов','Показать все','Доступно','Включено','В локальном кеше','Готово'],
    'zh-CN':['项','查看全部','可用','已启用','本机缓存','已就绪'],
    'zh-TW':['項','查看全部','可用','已啟用','本機快取','已就緒']
  };
  for(const [code,values] of Object.entries(catalogUi))[strings[code].items,strings[code].viewAll,strings[code].available,strings[code].enabled,strings[code].cached,strings[code].ready]=values;
  const documentation={ar:'الوثائق',de:'Dokumentation',en:'documentation',es:'documentación',fr:'documentation',ja:'ドキュメント',ko:'문서',pt:'documentação',ru:'документация','zh-CN':'文档','zh-TW':'文件'};
  for(const [code,value] of Object.entries(documentation))strings[code].documentation=value;
  const inspectorUi={
    ar:['قيد التشغيل','ذكريات مفعّلة','حوالي','إعدادات','خوادم'],
    de:['laufen','aktivierte Erinnerungen','ca.','Konfigurationen','Server'],
    en:['running','enabled memories','about','configurations','servers'],
    es:['en ejecución','memorias activadas','aprox.','configuraciones','servidores'],
    fr:['en cours','mémoires actives','environ','configurations','serveurs'],
    ja:['実行中','件の有効なメモリ','約','件の設定','台のサーバー'],
    ko:['실행 중','개 활성 메모리','약','개 구성','개 서버'],
    pt:['em execução','memórias ativadas','aprox.','configurações','servidores'],
    ru:['выполняется','активных записей памяти','около','конфигураций','серверов'],
    'zh-CN':['正在运行','条启用','约','个配置','个服务器'],
    'zh-TW':['正在執行','筆啟用','約','個設定','個伺服器']
  };
  for(const [code,values] of Object.entries(inspectorUi))[strings[code].running,strings[code].memoryEnabled,strings[code].approximately,strings[code].configurations,strings[code].servers]=values;
  const chineseName={ar:'阿拉伯语',de:'德语',en:'英语',es:'西班牙语',fr:'法语',ja:'日语',ko:'韩语',pt:'葡萄牙语',ru:'俄语','zh-CN':'简体中文','zh-TW':'繁体中文'};
  const englishName={ar:'Arabic',de:'German',en:'English',es:'Spanish',fr:'French',ja:'Japanese',ko:'Korean',pt:'Portuguese',ru:'Russian','zh-CN':'Simplified Chinese','zh-TW':'Traditional Chinese'};
  const displayNames=Object.fromEntries(languages.map(([code])=>[code,{ar:new Intl.DisplayNames(['ar'],{type:'language'}).of(code),de:new Intl.DisplayNames(['de'],{type:'language'}).of(code),en:englishName[code],es:new Intl.DisplayNames(['es'],{type:'language'}).of(code),fr:new Intl.DisplayNames(['fr'],{type:'language'}).of(code),ja:new Intl.DisplayNames(['ja'],{type:'language'}).of(code),ko:new Intl.DisplayNames(['ko'],{type:'language'}).of(code),pt:new Intl.DisplayNames(['pt'],{type:'language'}).of(code),ru:new Intl.DisplayNames(['ru'],{type:'language'}).of(code),'zh-CN':chineseName[code],'zh-TW':new Intl.DisplayNames(['zh-TW'],{type:'language'}).of(code)}]));
  displayNames['zh-TW']['zh-TW']='繁體中文';
  displayNames['zh-CN']['zh-TW']='簡體中文';
  window.WorkbenchI18n={languages,strings,displayNames,valid:code=>Object.hasOwn(strings,code),t:(code,key)=>strings[code]?.[key]??strings['zh-CN'][key]??key,option:(current,code)=>`${displayNames[code]?.[current]||englishName[code]}（${languages.find(x=>x[0]===code)[1]}）`};
})();
