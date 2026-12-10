# Contributing

Read [repository guidance](AGENTS.md), [current status](docs/IMPLEMENTATION_STATUS.md) and the relevant feature reference. Keep feature scope and security invariants unchanged unless specifically authorized.

Use one bounded change per commit; separate file movement, namespace changes, behavior changes and generated migrations. Preserve existing routes, database contracts and tests. Do not remove dynamically discovered MVC, Razor or DI code based only on textual searches.

Run `python scripts/quality/verify.py --browser --runtime without-sql` from the repository root after installing the documented prerequisites. A blocked runtime gate is not a successful validation. Use isolated allowlisted SQL only for SQL tests. No credentials or generated artifacts in commits.

Keep documentation subject-oriented. Historical reports are not current requirements. Add evidence and update status rather than creating a new daily work diary.
