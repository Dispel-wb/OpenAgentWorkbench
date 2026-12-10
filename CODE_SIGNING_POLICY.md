# Code signing and provenance policy

Open Agent Workbench uses separate trust mechanisms for its two Windows distribution formats.

## Portable EXE

The release workflow is intended to build the portable `OpenAgentWorkbench.exe` on a GitHub-hosted Windows runner from a public immutable commit. A completed run must be verified before claiming it created:

- a GitHub artifact attestation;
- a Sigstore keyless bundle tied to the repository, workflow path, and Git ref;
- a SHA-256 checksum file.

These records prove artifact origin and integrity. They are not Authenticode signatures and do not establish a Windows publisher identity. Windows may still show an unknown-publisher warning.

## Microsoft Store MSIX

The Store package uses the exact identity values assigned by Partner Center. The local build is unsigned and is uploaded only for Store certification. Microsoft signs the accepted MSIX and manages its installation, update, and uninstall. The Store signature covers the certified package; it does not sign a separately downloaded portable EXE.

## SignPath status

Application templates and a candidate workflow do not prove an active signing service or an application outcome. No current issuer confirmation is attached to this candidate. Do not describe it as Authenticode-signed until the exact released artifact verifies successfully.

## Automatic updater

Every channel, including Preview, requires Windows Authenticode content verification and an explicitly trusted publisher fingerprint or continuity with the verified installed signer. Hashes, HTTPS, provenance and a nonempty certificate subject alone do not authorize installation. The final helper repeats trust, product and version checks. An unsigned development build cannot use the automatic updater to install unsigned packages. Microsoft Store packages use Store-managed updates.

## Release controls

1. Build from locked dependencies on a GitHub-hosted Windows runner.
2. Verify reproducibility, run the full offline regression, and run the release security audit.
3. Create provenance for the exact portable EXE or submit the exact MSIX to Partner Center.
4. Record the final SHA-256 and verification result.
5. Repeat clean Windows, accessibility, independent security, and 72-hour four-core validation against the final promoted SHA-256.
6. Publish the already verified artifact without rebuilding it.

The provenance workflow cannot create or modify a GitHub Release. Store submission and release promotion require explicit maintainer action.

If a workflow identity, repository, account, or released binary may be compromised, maintainers stop distribution, preserve the affected hashes and logs, revoke or remove affected artifacts when possible, and publish a security advisory.

See the [provenance guide](docs/PROVENANCE.md), [Microsoft Store guide](docs/MICROSOFT_STORE.md), [privacy policy](PRIVACY.md), [security policy](SECURITY.md), and [release process](docs/RELEASE_PROCESS.md).
