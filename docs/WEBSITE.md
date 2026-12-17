# Website deployment

Static site entry: `docs/index.html`. No dependencies, JavaScript, analytics, forms or build tooling. Uses the original approved shield artwork copied from `store-assets/branding/SysHealth-Pro-Logo.svg`.

## Enable GitHub Pages

1. In the repository, select Settings → Pages.
2. Source: Deploy from a branch.
3. Branch: `develop/v3.1-beta`; folder: `/docs`.
4. Save and inspect the Pages deployment status in Actions.
5. Once deployed, test `https://maigatechlab.github.io/SysHealth-Pro/`, `guide.html` and `privacy.html`.

The website is public, but the Store download remains private. This step does not merge the application branch or publish a GitHub release. When a future merge is approved, change the publishing source to main /docs.

After successful deployment, the public privacy URL can be used in Partner Center at the next approved listing update. Until then, retain the accessible existing policy URL. Do not change availability or submit a Store update just for website deployment.

Screenshots must be authentic, synthetic or redacted, and approved for public display. They are not currently tracked; do not substitute fabricated screenshots. Add them after review.

## Pre-launch enhancements

The public Pages deployment is configured on the development branch. Home, guide, privacy and changelog have canonical and social metadata; the social preview uses the existing branded hero PNG, not a fabricated UI. Sitemap and software structured data do not assert public download access. GitHub project sites share the host root: `docs/robots.txt` is served at `/SysHealth-Pro/robots.txt`, not the origin `/robots.txt`, so submit the sitemap directly through a verified search console if desired. No search-console verification or external tracking was added.

Gallery CSS and accessible figure markup are integrated with six reviewed screenshots under `docs/assets/screenshots/`. Captions identify their 3.1.1.0 synthetic demonstration origin. Keep the private Store link until explicit public release approval.

## Application screenshot gallery

Six reviewed screenshots from the 3.1.1.0 synthetic Community demonstration are included under `docs/assets/screenshots/`. The visible title bars and page captions preserve that version and synthetic-data disclosure. They are not proof of a real diagnostic scan. Refresh them from the current 3.1.2 build before the public launch; keep all privacy safeguards.
