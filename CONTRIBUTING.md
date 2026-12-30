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

These heuristics cannot establish anonymity. Review false positives by context and add narrow exceptions with synthetic tests. Include ignored outputs, Git history, media, compressed files and release bundles in the [release review](docs/RELEASE_REVIEW.md).
