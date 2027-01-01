# Building and releasing the Windows app

`scripts/Publish-Windows.ps1` builds the installer, and the **Installer** workflow
(`.github/workflows/build-installer.yml`) runs it on a GitHub-hosted Windows computer. Neither publishes
anything: the installer stays a workflow artifact until the owner gives it to someone.

## Build

On GitHub, run the **Installer** workflow from the Actions tab and download `VietnamNest-bo-cai`. On a Windows PC
with PowerShell 7, the .NET 10 SDK and Python 3:

```powershell
./scripts/Publish-Windows.ps1                     # the <Version> in src/OpenNest/OpenNest.csproj
./scripts/Publish-Windows.ps1 -Version 1.0.0 -LicensePublicKey (Get-Content khoa-cong-khai.txt)
```

Without a public key the result is a test copy with no limits; [ban-hang.md](ban-hang.md) explains keys and
selling. The script refuses an existing output folder and stops when:

- a text was not turned into Vietnamese (`RequireLocalizedTexts`);
- a library has no license that `scripts/third_party_notices.py` can show, or is a version that may not be sold
  (`PINNED` there: PDFsharp 6.5 and later, SixLabors.Fonts 2 and later);
- one of the app's own files holds an address of OpenNest's author;
- a nesting engine does not load from the packed files.

The package is self-contained. It leaves out the writers and machines for American shops (`OpenNest.Posts.*`,
`Machines/cincinnati-*`) and `onnxruntime.dll`: the angle model it would run is not shipped, and
`AnglePredictor` checks for the model before it touches the runtime. Vietnamese help is packed from `help/vi`
once that folder holds a built site (`index.html` and `topics.json`); the English help in `help/docs` describes
OpenNest and is never shipped.

## What is checked

The workflow installs the result on a second, fresh computer with `scripts/Test-Installer.ps1`: silent install, both
windows open, the app runs on its own .NET and opens no connection for 80 seconds, `--tu-kiem` makes a sign's cut
files, removal leaves no program files, and the shop's data and an OpenNest installed beside it stay as they
were. Its screen pictures are in the `installer-shots` artifact. Run the script only on a throwaway computer.

It does not show that files cut right on a real machine, or how the app looks on a shop's own PC.
The installer is not signed, so Windows warns before running it.

## Server image

`Server image` validates relevant PRs without registry login,
package-write permissions, or registry upload; `master` pushes run the same gates
and then publish a development image (below). It builds/tests with .NET 10, records pinned
SDK/runtime base digests, builds a single-platform `linux/amd64` image without cache
or attestations (`--provenance=false --sbom=false`), and runs the real-client
container persistence/backup/restore smoke. 
Publication requires an explicit, owner-approved `Server image` dispatch **from
`master`**, naming an existing strict `vX.Y.Z` tag (no prerelease suffix, leading
zero, or extra suffix). Publishing a GitHub Release, stable or pre-release, starts
the workflow but runs none of its jobs; it never builds, validates or publishes an
image. Every desktop release includes the matching server image: dispatch it from the same tag and
wait for `verify-published` before making the desktop release public. The tag must resolve to a full commit already on
`master`. The dispatch intentionally resolves the approved existing tag, not the
workflow's `master` SHA. The job checks out that exact source, reruns all
server/image gates, and pushes the *same smoked image* to
`ghcr.io/ajisaacs/opennest-server:X.Y.Z` and `:sha-<full-commit>` only. Both tags must
be absent; retries after even a partial upload stop instead of overwriting. There
are no `latest`, major, or minor aliases. Do not dispatch just to test publication.

### Development images

Every `master` push in `ajisaacs/OpenNest` that touches server paths runs
`publish-dev` instead of `validate`: the same build, server tests and container
smoke, then the same fail-closed package preflight and exact registry readback as a
release. It pushes `dev-<first 8 characters of the commit>`, which must be absent
and never moves, and moves the rolling `dev` tag to it. The image version is
`X.Y.Z-dev.N` (the minor after the newest `vX.Y.Z` tag, N the commit count), so a development image never takes a release's
`X.Y.Z` or `sha-<commit>` tags and a later release of the same commit still
publishes. Runs queue in push order and are never cancelled mid-upload. A rerun of
the same commit stops at the existing `dev-<commit>` tag. Only server tests gate it,
not the full cross-platform suite, and there is no separate pulled-image job, so a
development image is not a verified release. Deploy one by its `dev-<commit>` tag
(`scripts/Deploy-Server.ps1 -Published dev-<commit>`) rather than `dev`, so the
stack stays pinned to one build.

The image is **public**: the source repository is public, and
anyone may pull the image without a GitHub login. Publishing it does not make a
server reachable; the server has no authentication and stays on a trusted LAN
(see [nest storage](nest-storage.md#deploying-with-compose)).

The job builds, tests and smokes the tag's own tree, but the publication policy
(preflight before upload and readback after it) always comes from `master`'s copy
of `scripts/server_image_release.py`, so an older tag publishes under the current
policy. The job uses only its scoped `GITHUB_TOKEN`. An existing package must be public
and linked to `ajisaacs/OpenNest`; a private package or one linked to another
repository stops the job before upload. The first publication creates the
package: GitHub's own package-not-found response is accepted only when the
registry also reports the repository unknown, because a package hidden from the
token still has a registry repository. Every other metadata error, denial,
reduced registry scope or failed tag-list read stops the job. Because the source
repository is public and the image carries its `org.opencontainers.image.source`
label, the new package is linked to the repository and public. The job rechecks
public visibility and association after upload, and the clean-runner
verification pulls the returned digest **without logging in**, which proves
anonymous pulls work.

If a first publication fails that recheck (the package came out private), the two
tags are already uploaded and a retry refuses them: in the package settings make
it public and confirm the anonymous pull by hand, or delete the package and
dispatch again. There is no extra PAT or bypass setting, and no workflow changes
visibility.

The local gate reads `docker image save` to hash the actual config and verify each
layer against its ordered uncompressed rootfs digest. It rejects unexpected
indexes/attestations. Smoke and tagging use the inspected immutable Docker ID,
not a mutable local tag, and readback must match that pre-smoke identity. Success
requires exact readback of both manifest digests, `linux/amd64`, OCI labels, config
bytes, and the full layer/rootfs chain identifying that same smoked image.
A **separate clean job** pulls the returned manifest digest, independently checks
its saved config/layers, and repeats the real-client smoke using tools checked out
from that source commit. Only its pass verifies the image.

Artifacts retain TRX, explicit logs, and safe provenance. Docker's store-dependent
`Id`, the config blob digest, and the registry manifest digest are separate values:
classic Docker may use the config digest as `Id`, while containerd may use a
manifest or index digest. Disabling attestations does not make `Id` a config
digest. Temporary image-save archives are deleted, never uploaded. Artifacts
never include smoke state JSON, databases, nest archives, Docker auth configs, or
credentials.
A failed publication/verification is not a release acceptance; inspect its logs
and any partial tags with the owner before choosing a new approved version.

For a local read-only check of the release guards:

```sh
python3 -m unittest discover -s scripts -p test_server_image_release.py -v
```

Deployment is deliberately separate; use the verified digest and the
[pull/Compose procedure](nest-storage.md#deploying-with-compose). No
publication, release creation, deployment, or visibility change is implied by
adding or validating this workflow.
