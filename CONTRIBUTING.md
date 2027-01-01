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

A human maintainer reviews every pull request before merge. Required CI is evidence, not approval. Review architectural scope, supported platforms, security and privacy, safety consequences, dependency licensing, documentation, migrations and full unfiltered tests. The sole-maintainer ruleset has zero mandatory peer approvals; the maintainer records a self-review and remains responsible for the merge decision. Safety-sensitive changes still require explicit review of fail-safe behavior.

### Current GitHub repository settings

These settings were configured manually in GitHub. Recheck them when workflows or repository ownership change:

- The `main` ruleset requires pull requests, all five checks below, an up-to-date branch and resolved conversations. It has zero required peer approvals for sole-maintainer operation. Merge commits and squash merges are allowed.
- The `develop` ruleset blocks branch deletion and force pushes. Direct pushes are temporarily permitted.
- Require these exact status checks: `Build and regression / .NET regression (ubuntu-latest)`, `Build and regression / .NET regression (windows-latest)`, `Build and regression / Linux ARM64 self-contained publish`, `Build and regression / Docker multi-architecture build`, and `Repository privacy / Privacy scan and sentinel tests`.
- Private vulnerability reporting, dependency graph, Dependabot alerts, security and malware alerts, CodeQL, secret protection and push protection are enabled. AI scans are disabled.
- Actions require full-length commit SHA pins. External contributor workflows require approval. The default workflow token is read-only, and Actions cannot create or approve pull requests.
- GitHub Pages is restricted to `main` and requires manual maintainer approval. Administrator bypass is disabled.
- Docker publication jobs remain statically disabled in workflow code. Re-enable them only in a separately approved public-release change. Pull-request validation has no repository secrets and cannot publish Docker images.

Use squash merges for feature branches into `develop`. Promote `develop` to `main` with a merge commit so the integration history remains visible. GitHub's settings and organization policy can change; verify these values periodically.

These heuristics cannot establish anonymity. Review false positives by context and add narrow exceptions with synthetic tests. Include ignored outputs, Git history, media, compressed files and release bundles in the [release review](project-docs/RELEASE_REVIEW.md).
