# Contributing safely

ALS is a general-purpose weather server. Keep deployment policy and site configuration outside the repository. Apply the same review to comments, examples, workflows, reports, test inputs, screenshots and files ignored by Git. Public project credits and Git authorship are intentional.

- Use reserved documentation networks, for example `192.0.2.10` and `2001:db8::10`, and names under `example.invalid`. Keep localhost, wildcard listener defaults and actual protocol ports intact. Avoid restricting traffic in application code.
- Use generated station and device identities, documentation MAC addresses, example organizations and buckets, and dashboard variables. Reference a credential file without including its contents. Never use a real secret as test input or as a scanner signature.
- Keep originals, local configuration and evidence in private storage outside the checkout. On Unix use owner-only directories and files. Verify backup integrity before redaction. Preserve results, caveats, acceptance criteria and steps to reproduce. Remove personal paths, geographic clues, exact collection dates, identifiers and network topology.
- Reconstruct fixtures from permitted fields. Replace identifying headers, query aliases and bodies. Shift all related clocks together. Verify missing fields, zeros, precision, order, units and relative timing against the private originals. Check images frame by frame and strip metadata.
- If a suspected credential is found, stop publication. Report the location and revision privately without quoting content. Ask the owner to revoke or rotate it. Obtain separate approval before changing shared history.

## Local review

From the repository root with Python 3.10 or later, run

```sh
python3 -B tools/test_privacy_check.py
python3 -B tools/privacy_check.py
python3 -B tools/privacy_check.py --staged
```

The default checks tracked working files and nonignored untracked files. The last command checks every blob in the index, including partially staged versions. Diagnostics give a one-based file number and line without disclosing names or values. Match the number privately against the NUL-separated order of `git ls-files -co --exclude-standard -z` or `git ls-files --stage -z` respectively. Line zero means file-level review.

To opt in to the pre-commit hook, first check for an existing hook or hooks path. If none needs preserving, run `chmod +x .githooks/pre-commit` and `git config --local core.hooksPath .githooks`. Otherwise invoke the two commands in that hook from your existing pre-commit process. CI runs the synthetic tests and working-file scan on pushes and pull requests without deployment credentials.

## Pull requests and review

Open a pull request against `develop` unless a maintainer directs otherwise. Describe the user-visible change, compatibility impact and test evidence. Include synthetic regression data. Never request review by embedding private deployment evidence.

A human maintainer must review and approve every pull request before merge. Required CI is evidence, not approval. The maintainer checks architectural scope, supported platforms, security and privacy, safety consequences, dependency licensing, documentation, migrations and full unfiltered tests. At least one qualified maintainer reviews safety-sensitive changes. Do not merge your own change solely because automation is green.

### Maintainer GitHub settings

Configure these settings manually in repository settings after reviewing the workflows and repository access:

- Protect `main` and `develop`. Require pull requests and at least one approval. Dismiss stale approvals when commits change, and require approval from someone other than the last pusher where available.
- Require successful `Build and regression` and `Repository privacy` checks on both branches. Require the branch to be up to date before merge. Restrict force pushes and branch deletion.
- Require these exact status checks: `Build and regression / .NET regression (ubuntu-latest)`, `Build and regression / .NET regression (windows-latest)`, `Build and regression / Linux ARM64 self-contained publish`, `Build and regression / Docker multi-architecture build`, and `Repository privacy / Privacy scan and sentinel tests`.
- Disable direct pushes and bypass for routine work. Keep administrator bypass only for documented emergencies.
- Enable private vulnerability reporting, dependency graph, Dependabot alerts and security updates if available, and configure notification ownership. Review Actions settings for least-privilege default token permissions and approval of external fork workflows.
- Keep release workflows maintainer-controlled and outside the pull-request path. Docker publication jobs are statically disabled in workflow code; re-enable them only in a separately approved public-release change. Any automatic publication must depend on a protected branch whose merges require human approval. Do not add repository secrets to pull-request validation. Review environment protection and required reviewers before publication.

GitHub plan and organization policy can change which settings are available. Record unavailable protections and compensating review measures.

These heuristics cannot establish anonymity. Review false positives by context and add narrow exceptions with synthetic tests. Include ignored outputs, Git history, media, compressed files and release bundles in the [release review](docs/RELEASE_REVIEW.md).
