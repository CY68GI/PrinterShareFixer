# Spec Delta

## Purpose

Provides reliable and trustworthy delivery of signed application updates from GitHub, with optional user-configured compatible mirrors, bounded source selection and manual recovery. The product does not operate or require a production mirror network.

## ADDED Requirements

### Requirement: GitHub remains the canonical release source
The update system SHALL treat the configured GitHub repository and its published release metadata as the canonical release identity unless a trusted signed manifest provides an equivalent release record.

#### Scenario: Canonical release metadata is available
- **WHEN** the updater checks for updates and GitHub release metadata is available
- **THEN** the discovered version and release asset identity come from that canonical metadata

### Requirement: GitHub is the default update source
The application SHALL use GitHub Releases as its default source and SHALL NOT require a project-operated production mirror for update delivery.

#### Scenario: No custom mirror is configured
- **WHEN** the user has not configured any mirror
- **THEN** update checks and downloads use GitHub Releases without contacting a third-party proxy

### Requirement: Mirror candidates are user-overridable
The application SHALL provide a user-visible setting or supported configuration that can add or disable compatible mirror candidates while preserving the existing single-mirror configuration behavior.

#### Scenario: User supplies custom mirrors
- **WHEN** the user configures one or more custom mirror endpoints
- **THEN** the updater uses those endpoints according to the selected source policy and records the effective configuration

### Requirement: Automatic source selection uses a lightweight probe
In automatic mode, the updater SHALL probe GitHub and user-enabled mirror candidates with bounded timeouts before downloading the complete package and SHALL select a healthy source using measurable latency and availability.

#### Scenario: One mirror is faster
- **WHEN** GitHub and multiple mirrors are reachable and one mirror has lower probe latency
- **THEN** the updater selects the healthy lower-latency source for the package download

#### Scenario: All probes are slow
- **WHEN** every candidate exceeds the configured probe timeout
- **THEN** the updater reports the timeout and offers a manual download path instead of waiting indefinitely

### Requirement: Download failure triggers controlled fallback
The updater SHALL attempt another eligible source when a source fails before a validated package is obtained, and SHALL stop after a bounded number of attempts.

#### Scenario: Primary GitHub download is blocked
- **WHEN** the GitHub asset request fails or times out
- **THEN** the updater tries the next eligible mirror and reports each attempt in the update log

#### Scenario: Trusted hash or manifest signature validation fails
- **WHEN** a downloaded package fails trusted SHA-256 validation or its signed manifest cannot be trusted
- **THEN** the updater rejects that package, deletes the unvalidated staging artifact, and does not treat the source as successful

### Requirement: Trusted update metadata is mandatory
Every accepted update package SHALL have a trusted SHA-256 value from canonical GitHub metadata or a valid product-signed manifest. The application SHALL NOT require Authenticode, a code-signing certificate, or a certificate trusted by the user's computer.

#### Scenario: Mirror omits integrity metadata
- **WHEN** a mirror response does not provide or reference trusted integrity metadata
- **THEN** the updater refuses to install that package

#### Scenario: Executable is unsigned but package metadata is trusted
- **WHEN** an update executable has no Authenticode signature but the package matches trusted metadata and its SHA-256
- **THEN** the updater accepts the package for staging and installation

### Requirement: User can choose the source policy
The graphical interface and CLI SHALL expose the source policies `Auto`, `GitHub only`, and `Mirror preferred` while preserving the default policy selected by the product.

#### Scenario: User chooses GitHub only
- **WHEN** the user selects `GitHub only`
- **THEN** the updater does not download from mirrors and reports GitHub failures without falling back to a mirror

#### Scenario: User chooses Mirror preferred
- **WHEN** the user selects `Mirror preferred` and a user-enabled mirror is healthy
- **THEN** the updater tries mirrors first and retains GitHub as the final eligible fallback where the policy permits it

### Requirement: Source attempts are observable
The updater SHALL report the selected source, probe duration, fallback attempts, failure category, and final integrity result to user-visible progress and logs without exposing secrets.

#### Scenario: Update succeeds through a mirror
- **WHEN** the package is downloaded and validated from a mirror
- **THEN** the update status identifies that mirror and the integrity checks that passed

#### Scenario: Every source fails
- **WHEN** no source yields a valid package
- **THEN** the update status provides a concise failure summary and a manual GitHub Releases link

### Requirement: Public third-party proxies are user opt-in
Third-party public GitHub proxies SHALL NOT be enabled as default sources and SHALL be contacted only when the user explicitly configures them.

#### Scenario: Public proxy is not configured
- **WHEN** a public proxy is not present in the user configuration
- **THEN** the updater never contacts that proxy

### Requirement: Manual update remains available
The updater SHALL preserve a manual GitHub Releases download path when automatic checks, probes, downloads, or validation fail.

#### Scenario: Automatic update is unavailable
- **WHEN** all automatic update checks or downloads fail
- **THEN** the user can open the canonical release page and install the package manually
