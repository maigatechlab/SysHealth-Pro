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

Gallery CSS is ready. Add only reviewed screenshots to `docs/assets/screenshots/` and link them in an accessible figure gallery. Until the actual six files are supplied, no empty image tags or fabricated application screenshots are published. Keep the private Store link until explicit public release approval.
