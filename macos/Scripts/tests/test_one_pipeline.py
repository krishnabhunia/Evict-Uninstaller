"""One pipeline for Windows and macOS (Krishna, 12-13 Dec 2026).

A push or pull request starts one run of .github/workflows/windows.yml. Its `changes` job decides which platform's
jobs run; the native Mac jobs are the macos-* jobs. These tests keep that shape, and keep the rule that proves a
native Mac release identical in its two implementations (scripts/fetch_macos_bundle.py and the publish job).
"""
import importlib.util
from pathlib import Path
import re
import subprocess
import sys
import unittest

ROOT = Path(__file__).resolve().parents[3]
WORKFLOWS = ROOT / ".github/workflows"
sys.path.insert(0, str(ROOT / "scripts"))
SPEC = importlib.util.spec_from_file_location("one_pipeline_bundle", ROOT / "scripts/fetch_macos_bundle.py")
BUNDLE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(BUNDLE)

WINDOWS_JOBS = ["build", "retire-stable-pr-test", "prepare-beta", "plan-beta", "reserve-beta", "freeze-beta", "pr-build",
                "mac-package", "package", "validate-dispatch", "publish", "verify-published-update",
                "verify-published-macos", "cleanup-beta-source", "cleanup-artifacts"]
MAC_JOBS = ["macos-plan", "macos-freeze", "macos-build", "macos-publish", "macos-cleanup-artifacts", "macos-cleanup-source"]


class OnePipelineTests(unittest.TestCase):
    def setUp(self):
        if (WORKFLOWS / "macos.yml").exists():
            # A frozen beta source carries main's workflow tree: the build of the pull request that folds the two
            # workflows together still sees the separate macos.yml. Its plan job tested the new file on the PR source.
            subject = subprocess.check_output(["git", "log", "-1", "--format=%s"], cwd=ROOT, text=True).strip()
            if subject.startswith(("macOS beta ", "Windows beta ")):
                self.skipTest("Frozen beta source carries main's older workflows")
        self.workflow = (WORKFLOWS / "windows.yml").read_text(encoding="utf-8")
        self.jobs = re.findall(r"(?m)^  ([A-Za-z0-9_-]+):$", self.workflow.split("\njobs:\n", 1)[1])

    def job(self, name):
        text = self.workflow.split(f"\n  {name}:\n", 1)[1]
        return re.split(r"(?m)^  (?:[A-Za-z0-9_-]+:|#.*)$", text, maxsplit=1)[0]

    def condition(self, name):
        return next(line.strip() for line in self.job(name).splitlines() if line.startswith("    if:"))

    def test_one_workflow_file_holds_the_jobs_of_both_platforms(self):
        self.assertEqual(sorted(path.name for path in WORKFLOWS.glob("*.y*ml")), ["windows.yml"])
        # verify-repository-case tests the repository-name gates on the workflow of the change itself (PR #50).
        self.assertEqual(self.jobs, ["changes", "verify-repository-case"] + WINDOWS_JOBS + MAC_JOBS)
        # test_native_freeze.py reads the script of the last job to the end of the file.
        self.assertEqual(self.jobs[-1], "macos-cleanup-source")

    def test_a_change_to_either_platform_starts_the_one_run(self):
        events = self.workflow.split("\non:\n", 1)[1].split("\npermissions:", 1)[0]
        paths = [line.strip() for line in events.splitlines() if line.strip().startswith("paths:")]
        self.assertEqual(len(paths), 2)   # push and pull_request
        for line in paths:
            for path in ("'windows/**'", "'macos/**'", "'scripts/**'", "'.github/release-policy.json'",
                         "'.github/workflows/windows.yml'"):
                self.assertIn(path, line)

    def test_changes_job_reads_no_repository_code_and_only_reads(self):
        job = self.job("changes")
        self.assertNotIn("actions/checkout", job)
        self.assertNotRegex(job, r"(?m)^\s+run:")
        self.assertNotIn("write", job.split("    steps:\n", 1)[0])
        self.assertIn("windows: ${{ steps.pick.outputs.windows }}", job)
        self.assertIn("macos: ${{ steps.pick.outputs.macos }}", job)
        # A listing that fails or is cut off must never skip a platform.
        self.assertIn("windows = true; macos = true; why = 'listing the changed files failed", job)

    def test_every_root_job_waits_for_the_platform_decision(self):
        for name in ("build", "retire-stable-pr-test", "prepare-beta", "pr-build"):
            with self.subTest(job=name):
                self.assertRegex(self.job(name), r"(?m)^    needs: (changes|\[changes, [^\]]+\])$")
                self.assertIn("needs.changes.outputs.windows == 'true'", self.condition(name))
        self.assertIn("    needs: changes\n", self.job("macos-plan"))
        self.assertIn("needs.changes.outputs.macos == 'true'", self.condition("macos-plan"))
        # Every other Mac job hangs off macos-plan, so it is skipped with it.
        for name in MAC_JOBS[1:]:
            with self.subTest(job=name):
                self.assertRegex(self.job(name), r"(?m)^    needs: (macos-plan|\[macos-[a-z, -]+\])$")

    def test_windows_release_on_main_starts_after_the_mac_jobs_of_the_run(self):
        self.assertIn("    needs: [changes, macos-publish]\n", self.job("build"))
        condition = self.condition("build")
        # Whatever the Mac result was (skipped, failed): only a cancelled run stops the Windows release.
        self.assertIn("!cancelled()", condition)
        self.assertNotIn("needs.macos-publish.result", condition)

    def test_mac_release_proof_is_the_same_in_both_implementations(self):
        self.assertEqual(BUNDLE.SUITE_WORKFLOW, ".github/workflows/windows.yml")
        publish = self.job("publish")
        self.assertIn("const samePipeline = isNative && nativeRun.path === '" + BUNDLE.SUITE_WORKFLOW + "';", publish)
        expected = "{" + ", ".join(
            "'" + name + "': [" + ", ".join("'" + step + "'" for step in steps) + "]"
            for name, steps in BUNDLE.PIPELINE_JOBS.items()) + "}"
        self.assertIn("const requiredJobs = samePipeline ? " + expected + " :", publish)
        # Every name the proof asks for is a job of this workflow, and the step is a step of the Mac build.
        for name, steps in BUNDLE.PIPELINE_JOBS.items():
            self.assertIn(name, self.jobs)
            for step in steps:
                self.assertIn("      - name: " + step + "\n", self.job(name))
        # The proof ends when the publishing job ended, not when the whole run ended.
        self.assertIn("jobs.find(job => job.name === 'macos-publish').completed_at", publish)
        # Releases from the separate Mac workflow (mac-v1.2.1 and older) keep needing their whole successful run.
        self.assertIn("(!samePipeline && (nativeRun.status !== 'completed' || nativeRun.conclusion !== 'success'))", publish)

    def test_mac_transfer_copies_are_removed_only_after_publication(self):
        job = self.job("macos-cleanup-artifacts")
        self.assertIn("if: always() && needs.macos-publish.result == 'success'", job)
        self.assertNotIn("actions/checkout", job)
        self.assertNotIn("contents: write", job)


if __name__ == "__main__":
    unittest.main()
