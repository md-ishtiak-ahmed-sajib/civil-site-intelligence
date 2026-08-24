# Civil Site Intelligence documentation

This index identifies the canonical document for each subject. Application code
and manifests remain the source of truth for implemented behavior; the
implementation-status record explains what has and has not been verified.

## Source-of-truth map

| Subject | Canonical document |
| --- | --- |
| Product purpose and requirements | [Product requirements](product/requirements.md) |
| User-facing features, plans, limitations, and roadmap | [Product features](product/features.md) |
| Verified project phases and current phase | [Development phases](product/development-phases.md) |
| System components, data flow, routes, and technical stack | [Architecture](engineering/architecture.md) |
| UI tokens, components, and responsive behavior | [Design system](engineering/design-system.md) |
| Coding and change conventions | [Development rules](engineering/development-rules.md) |
| Local build, run, test, and PWA preview | [Local development](engineering/local-development.md) |
| Azure deployment and configuration | [Deployment runbook](operations/deployment.md) |
| Operational security, privacy, and retention controls | [Security and privacy engineering](operations/security-privacy.md) |
| Approved source endpoints, schemas, and approval process | [U.S. source contracts](operations/source-contracts.md) |
| Representative-site release validation | [Golden-site matrix](quality/golden-site-matrix.md) |
| Civil and environmental interpretation approval | [Professional review](quality/professional-review.md) |
| Current implementation and release blockers | [Implementation status](release/implementation-status.md) |
| Concise latest-session handoff and next task | [Release memory](release/memory.md) |
| Inputs and approvals the publisher must provide | [Owner release checklist](release/owner-release-checklist.md) |
| PWABuilder and Partner Center procedure | [Microsoft Store release](release/microsoft-store-release.md) |
| Draft Store listing content | [Store submission draft](release/store-submission-draft.md) |
| Signing and package-integrity rules | [Code-signing policy](release/code-signing-policy.md) |
| Public-facing privacy policy source | [Privacy policy](legal/privacy-policy.md) |
| Public-facing commercial terms source | [Terms of use draft](legal/terms-of-use-draft.md) |
| Public support content | [Support page](legal/support.md) |
| Public account export/deletion guidance | [Account data controls](legal/account-data.md) |

## Repository-level documents

- [README](../README.md) — technical overview and quick start.
- [AGENTS](../AGENTS.md) — fast project guide for Codex and contributors.
- [LICENSE](../LICENSE) — proprietary source license.
- [NOTICE](../NOTICE) — publisher, data-source, and attribution notice.
- [THIRD_PARTY_NOTICES](../THIRD_PARTY_NOTICES.md) — shipped dependency inventory and notices.

The web component keeps its focused instructions in
[`apps/web/README.md`](../apps/web/README.md).

## Documentation rules

- Put new documents in the closest subject folder; keep only conventional
  repository and legal-distribution files at the root.
- Update an existing canonical document instead of creating a duplicate status,
  roadmap, privacy, architecture, or release checklist.
- Link to detailed material rather than repeating it across multiple files.
- Keep release claims evidence-based. Production deployment, legal approval,
  professional review, provider approval, Store certification, and the soak are
  incomplete until the implementation status and owner checklist record proof.
- Treat `Not-connected-to-project` as excluded reference/archive material. It is
  not part of the product, package, workspace, solution, or documentation set.

## Source precedence

When documents disagree, use this order:

1. Current application code, manifests, migrations, and infrastructure.
2. `src/CivilSite.Core/ModuleCatalog.cs` and `src/CivilSite.Core/Models.cs` for
   module and report contracts.
3. [Implementation status](release/implementation-status.md) for verified
   progress and blockers.
4. The subject-specific canonical document listed above.
5. Git history for evidence-supported project phases only.
