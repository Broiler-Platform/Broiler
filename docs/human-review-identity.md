# Human Review identity

Record a declaration review with your GitHub login on its existing `Hairs-Human:` or
`Broiler-Human:` line. Use the same login for the `reviewer`, note `author`, or
`resolvedBy` fields in HAIRS file review records. In a hand-written `HUMAN_REVIEW.md`
attestation, use `- Reviewer GitHub login: your-login`. The identity check accepts
existing reviewer handle and GitHub profile fields too.

Sign the commit with a signing key registered to the GitHub account you use to
commit. Each commit that adds or changes an attributed review must have a verified
signature and a GitHub **committer** account matching the login on every decision
changed by that commit. Use individual commits for reviews by different people.
Keep those signed commits when merging a review PR. A squash or rebase that
rewrites their committer or signature can fail the push check.

`PENDING` contains no reviewer claim. HAIRS may carry the same reviewer and
fingerprint into `STALE; Previous=…`, fill in the unchanged declaration fingerprint,
and regenerate the review ledger from the source records. Those operations do not
require the generator to sign as the original reviewer. Changing an active
decision's fingerprint or assessment does require the named reviewer's signature.

## GitHub setup

The [shared workflow](../.github/workflows/review-identity-check.yml) reads commit
objects on pull requests and pushes, including branch and tag pushes. It uses
GitHub’s commit signature and account records. The PR workflow uses trusted base
workflow code and reads incoming files as data.

Publish the shared workflow and its script on `Broiler-Platform/Broiler`'s
`main` before publishing the caller workflows. To block merges until the check
passes, require pull requests on the default branch and make
`broiler/human-review-identity` a required status check from GitHub Actions.
The workflow publishes that status on the verified PR head commit. A push
workflow reports commits after the push, so the PR requirement is how to prevent
direct pushes from bypassing the merge gate.

Use the **Human Review identity** workflow's manual dispatch with a pull request
number to recheck an open PR after rollout. Broiler.VM also dispatches a recheck
after its review generator pushes a follow-up commit.

The root [Human Review workflow](../.github/workflows/human-review.yml) separately
reports review coverage and stale file reviews using the pinned HAIRS CLI.
