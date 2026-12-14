# Tasks

## 1. Default Source and Explicit Opt-In

- [x] 1.1 Update update-source factory comments and diagnostics that still imply project-controlled or approved production mirrors; verify `UpdateSourceConfigurationLoader.CreateBuiltInSources` returns only the canonical GitHub source and default-source tests pass.
- [x] 1.2 Verify an empty user configuration produces no mirror candidate and no network request to a mirror or public proxy; add or strengthen the relevant source-configuration and integration assertions where coverage is missing.
- [x] 1.3 Verify `PSF_UPDATE_MIRROR`, `PSF_UPDATE_MIRRORS`, Settings, and CLI mirrors remain opt-in and continue to support `Auto`, `GitHub only`, and `Mirror preferred`; run the focused source, preferences, policy, and transport tests.

## 2. Release Workflow and Repository Boundary

- [x] 2.1 Audit `.github/workflows`, packaging files, configuration, and repository secret references; remove any obsolete production-mirror deployment, upload, credential rotation, or required external-mirror job, while retaining code-signing and signed-manifest secrets.
- [x] 2.2 Verify tagged releases publish and validate only the canonical GitHub Release assets, including the unified ZIP, `latest.json`, `latest.json.sig`, and checksum file; run the release artifact checks and inspect the workflow for mirror-upload dependencies.

## 3. Documentation and Support Boundary

- [x] 3.1 Update README and update guidance that currently refers to project-reviewed or project-owned mirrors so that GitHub is the only built-in source and user/public mirrors are clearly optional, with no project SLA.
- [x] 3.2 Update testing and troubleshooting documentation to distinguish deterministic loopback mirrors from production infrastructure, document public-proxy privacy and reliability risks, and verify all documented links and commands.
- [x] 3.3 Document manual GitHub Release recovery without requiring a mirror; verify the documented path still covers GitHub API failure, source outage, integrity failure, and update rollback.

## 4. Verification

- [x] 4.1 Run multi-source tests with local loopback GitHub and user-mirror fixtures, including no-config, slow mirror, failed mirror, successful fallback, and all-source failure; verify no production endpoint is used.
- [x] 4.2 Run the focused .NET tests, release-script tests, documentation checks, and a repository search for production mirror domains, upload credentials, CDN/object-storage requirements, and mandatory mirror publication; verify only intended opt-in documentation remains.
- [x] 4.3 Run `openspec validate --all --json`; verify the parent and both active child changes are valid and describe no required project-operated mirror deployment.

## Workflow follow-up

- Review the implementation and documentation diff before archival.
- Archive this change only after the no-production-mirror behavior, workflow boundary, and documentation checks have evidence.
- Do not request domains, cloud resources, mirror credentials, pricing approval, uptime monitoring, or production outage drills for this change.
