from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import check_review_identity as review


def header(decision, fingerprint="ABC123"):
    return f"// Hairs-AI: Fingerprint={fingerprint}\n// Hairs-Human: {decision}\nvoid Run() {{}}\n"


def verified(commit, login="alice", *, signature=True, account_type="User"):
    return {
        "sha": commit, "author": {"login": "alice"}, "pusher": {"login": "alice"},
        "committer": {"login": login, "type": account_type},
        "commit": {"verification": {"verified": signature}},
    }


class ReviewIdentityTests(unittest.TestCase):
    def test_only_the_verified_committer_can_claim_a_review(self):
        sha = "a" * 40
        review.require_committer(sha, ["Alice", "@ALICE"], lambda _: verified(sha))
        invalid = (
            verified(sha, "bob"),
            verified(sha, signature=False),
            verified(sha, "alice", account_type="Bot"),
            verified("b" * 40),
            {"sha": sha, "commit": {"verification": {"verified": True}}},
        )
        for metadata in invalid:
            with self.subTest(metadata=metadata), self.assertRaises(review.ReviewError):
                review.require_committer(sha, ["Alice"], lambda _: metadata)
        with self.assertRaises(review.ReviewError):
            review.require_committer(sha, ["web-flow"], lambda _: verified(sha, "web-flow"))

    def test_pending_and_safe_fingerprint_updates_do_not_create_a_new_claim(self):
        self.assertEqual({}, review.source_claims("", header("PENDING")))
        self.assertEqual({}, review.source_claims(header("alice"), header("alice; Fingerprint=ABC123")))
        self.assertEqual({}, review.source_claims(header("alice; Fingerprint=ABC123"),
                                                  header("STALE; Previous=alice@ABC123", "F0C000")))
        self.assertEqual({"line 2": "alice"}, review.source_claims(header("alice; Fingerprint=ABC123"),
                                                                  header("alice; Fingerprint=F0C000", "F0C000")))
        self.assertEqual({"line 2": "alice"}, review.source_claims(header("alice"),
                                                                  header("alice; Fingerprint=F0C000", "F0C000")))
        self.assertEqual({"line 2": "bob"}, review.source_claims(header("alice; Fingerprint=ABC123"),
                                                                header("STALE; Previous=bob@ABC123", "F0C000")))

    def test_review_record_checks_new_decisions_and_note_resolvers(self):
        old = '''{"file":"sample.cs", "status":"approved", "reviewer":"alice",
                  "notes":[{"id":"one","author":"alice","text":"please update"}]}'''
        updated = '''{"file":"sample.cs", "status":"approved", "reviewer":"alice",
                      "notes":[{"id":"one","author":"alice","text":"please update",
                                "resolution":{"resolvedBy":"bob", "text":"fixed"}}]}'''
        self.assertEqual({"resolution of note one": "bob"}, review.file_review_claims(old, updated))
        self.assertEqual({"file review": "bob"}, review.file_review_claims(
            old, old.replace('"reviewer":"alice"', '"reviewer":"bob"')))
        self.assertEqual({"file review": None}, review.file_review_claims("", '{"status":"approved"}'))
        self.assertEqual({}, review.file_review_claims("", '{"status":"unreviewed"}'))
        with self.assertRaises(review.ReviewError):
            review.file_review_claims("", '{"status":"approved","reviewer":"alice","reviewer":"bob"}')
        with self.assertRaises(review.ReviewError):
            review.file_review_claims("", '{"notes":[{"id":"one","author":"alice"},{"id":"one","author":"bob"}]}')

    def test_editing_a_legacy_inline_note_requires_the_named_reviewer(self):
        previous = header("alice").replace("void Run", "// Broiler-Human-Notes: Details\nvoid Run")
        latest = previous.replace("Details", "Updated details")
        self.assertEqual({"note on line 3": "alice"}, review.source_claims(previous, latest))

    def test_review_ledger_needs_an_identity_but_generated_status_is_a_projection(self):
        ledger = "# Review\n> **Status: APPROVED**\n- **Reviewer GitHub login:** Alice\n"
        self.assertEqual({"manual review record": "Alice"}, review.manual_review_claims("", ledger))
        self.assertEqual({"manual review record": None}, review.manual_review_claims("", "> **Status: APPROVED**"))
        generated = "# Review\nGENERATED - DO NOT EDIT MANUALLY.\n> **Status: PENDING**"
        self.assertEqual({}, review.manual_review_claims(generated, generated.replace("PENDING", "APPROVED")))
        self.assertEqual({"manual review record": "alice"}, review.manual_review_claims(
            generated, generated + "\n- Reviewer GitHub: alice"))

    def test_branch_creation_compares_against_the_current_default_branch(self):
        head, base = "1" * 40, "2" * 40
        event = {"after": head, "before": "0" * 40, "ref": "refs/heads/topic", "repository": {"default_branch": "main"}}
        with patch.object(review, "api", return_value={"object": {"sha": base}}) as get_ref:
            self.assertEqual((head, base), review.event_range("push", event, "Broiler-Platform/Broiler"))
            get_ref.assert_called_once_with("repos/Broiler-Platform/Broiler/git/ref/heads/main")


class ReviewHistoryTests(unittest.TestCase):
    def setUp(self):
        self.temp = self.enterContext(tempfile.TemporaryDirectory())
        self.repo = Path(self.temp)
        self.git("init", "--quiet", "-b", "main")
        self.git("config", "user.name", "Fixture")
        self.git("config", "user.email", "fixture@example.test")
        self.base = self.commit("Sample.cs", header("PENDING"))

    def git(self, *args):
        return review.git(self.repo, *args).decode().strip()

    def commit(self, file, contents, encoding="utf-8"):
        path = self.repo / file
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(contents, encoding=encoding)
        self.git("add", "--", file)
        self.git("commit", "--quiet", "-m", file)
        return self.git("rev-parse", "HEAD")

    def test_earlier_bad_commit_fails_even_when_a_later_commit_has_the_right_signer(self):
        incorrect = self.commit("Sample.cs", header("alice; Fingerprint=ABC123"))
        last = self.commit("Other.cs", header("alice; Fingerprint=ABC123"))
        total, checked, failures = review.validate_range(
            self.repo, last, self.base, lambda sha: verified(sha, "bob" if sha == incorrect else "alice"))
        self.assertEqual((2, 2), (total, checked))
        self.assertEqual(1, len(failures))
        self.assertIn(incorrect, failures[0])

    def test_merge_inherits_decisions_but_checks_a_decision_written_in_the_merge(self):
        self.git("switch", "--quiet", "-c", "review")
        feature = self.commit("Sample.cs", header("alice; Fingerprint=ABC123"))
        self.git("switch", "--quiet", "main")
        base = self.commit("README.md", "plain prose")
        self.git("merge", "--no-commit", "--no-ff", "review")
        merge = self.commit("Extra.cs", header("bob"))

        def metadata(sha):
            return verified(sha, "alice" if sha == feature else "carol")

        total, checked, failures = review.validate_range(self.repo, merge, base, metadata)
        self.assertEqual((2, 2), (total, checked))
        self.assertEqual(1, len(failures))
        self.assertIn(merge, failures[0])
        self.assertIn("Extra.cs", failures[0])
        self.assertNotIn("Sample.cs", failures[0])

    def test_utf16_annotations_and_legacy_review_json_are_checked(self):
        changed = self.commit("Utf16.cs", header("alice"), encoding="utf-16")
        last = self.commit(".broiler-review/Utf16.cs.review.json", '{"file":"Utf16.cs","status":"approved","reviewer":"bob"}')
        total, checked, failures = review.validate_range(
            self.repo, last, self.base, lambda sha: verified(sha, "alice" if sha == changed else "bob"))
        self.assertEqual((2, 2, []), (total, checked, failures))

    def test_moving_a_review_example_into_source_requires_its_reviewer(self):
        before = self.commit("Sample.cs.witness", header("alice"))
        self.git("mv", "Sample.cs.witness", "FromWitness.cs")
        self.git("commit", "--quiet", "-m", "Move example into source")
        after = self.git("rev-parse", "HEAD")
        total, checked, failures = review.validate_range(
            self.repo, after, before, lambda sha: verified(sha, "bob"))
        self.assertEqual((1, 1), (total, checked))
        self.assertEqual(1, len(failures))
        self.assertIn("FromWitness.cs", failures[0])


if __name__ == "__main__":
    unittest.main()
