# 0016. Hosting: static files on the existing cPanel host

- Status: Proposed
- Date: 2026-12-06

## Context

Headroom is a static Blazor WebAssembly app with no server side: all data stays in the browser
(ADR-0004). The plan listed hosting as open: Azure Static Web Apps, cPanel hosting or self-hosted.
steigis.ch already has a cPanel web host (LiteSpeed, reads Apache `.htaccess`, Let's Encrypt
certificates), and `headroom.steigis.ch` exists there with an FTP account for it.

## Decision drivers

- No extra cost or account for a static site.
- HTTPS (Web Audio worklets, service worker and storage need a secure context).
- Deep links (`/train/ring-out`) must open the app, not a 404.
- Precompressed files: the .NET runtime is about 9.5 MB, 2.8 MB as Brotli.
- A deploy must not break visitors who arrive in the middle of it.

## Options considered

1. **Azure Static Web Apps**: free tier, deploys from GitHub Actions, previews per PR. Another
   account and a CNAME; nothing it offers is needed yet.
2. **Self-hosted** behind the home Caddy: full control, but the home connection and machines
   become part of a public site.
3. **cPanel host at `headroom.steigis.ch`**, uploaded over FTPS. Chosen.

## Decision

- **GitHub Actions deploys** (`.github/workflows/deploy.yml`): after CI passes on a push to
  `main`, the tested commit is published; it can also be started by hand. The FTP password is the
  repository secret `HEADROOM_FTP_PASSWORD`; the job runs in the `production` environment, so
  GitHub lists every deploy with its commit.
- `deploy/deploy.py` runs `dotnet publish -c Release` and uploads `wwwroot` over FTP with TLS
  (data connections encrypted too). Before writing, it checks that the FTP root is what
  `https://headroom.steigis.ch/` serves. Assets go first, then `service-worker-assets.js`,
  `service-worker.js` and `index.html`, each under a temporary name and renamed. Fingerprinted
  `_framework` files already there are skipped; older ones are removed afterwards. Then it checks
  the live site: the new `index.html`, a deep link, and Brotli and gzip files with the right types.
- `deploy/htaccess` (uploaded as `.htaccess`): `.br`/`.gz` files are served when the browser
  accepts them, with the original type; every path that is not a file gets `index.html`;
  `Cache-Control: no-cache` everywhere (the service worker keeps the app offline, ADR-0015);
  no directory listings.
- The script also runs by hand (password from `HEADROOM_FTP_PASSWORD` or `~/.netrc`).

## Consequences

- Free, and on a host that is already kept up to date.
- Every merge to `main` goes live once CI passes; there are no previews per PR.
- The FTP account can write the whole site, so its password is only a repository secret, readable
  by workflows on this repository's own branches (not by pull requests from forks).
- If the host changes away from Apache-style `.htaccess`, the rewrite and compression rules have
  to be translated.
