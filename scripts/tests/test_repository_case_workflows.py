"""Execute workflow repository/URL gates with an in-memory GitHub API.

These cases run against the PR's workflow in verify-repository-case. Frozen beta
sources deliberately carry main's older workflows, which cannot test a new gate.
"""
from __future__ import annotations

from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
REPOSITORY = "krishnabhunia/Evict-Uninstaller"
MIXED = "KrIsHnAbHuNiA/eViCt-UnInStAlLeR"
HEAD = "a" * 40
NATIVE = "c" * 40
HISTORICAL = "cd62afeedd2838cfa1dda814ed8c6b9369e794ed"


def job_script(platform, job, step=None):
    path = ROOT / f".github/workflows/{platform}.yml"
    if platform == "macos" and not path.exists():
        # One pipeline: the native Mac jobs are the macos-* jobs of windows.yml. Only the frozen beta source of the
        # pull request that folded macos.yml into it still carries main's separate macos.yml.
        path, job = ROOT / ".github/workflows/windows.yml", "macos-" + job
    text = path.read_text(encoding="utf-8")
    block = text.split(f"\n  {job}:\n", 1)[1]
    block = re.split(r"\n  [A-Za-z0-9_-]+:\n", block, maxsplit=1)[0]
    if step:
        block = block.split(f"      - name: {step}\n", 1)[1]
    source = block.split("          script: |\n", 1)[1]
    lines = []
    for line in source.splitlines():
        if line.strip() and not line.startswith(" " * 12):
            break
        lines.append(line[12:])
    return "\n".join(lines)


RUNNER = r"""
const input = JSON.parse(require('fs').readFileSync(0, 'utf8'));
const outputs = {}, mutations = [], downloads = [], messages = [];
const data = value => ({data:value});
const notFound = () => Object.assign(new Error('Not found'), {status:404});
const core = {setOutput:(k,v) => {outputs[k]=v;}, info:m=>messages.push(m), warning:m=>messages.push(m),
  summary:{addHeading(){return this;}, addRaw(){return this;}, async write(){}}};
const fs = {
  lstatSync:() => {if(input.mode === 'windows_freeze') throw new Error('TRUSTED_FREEZE'); return {isFile:()=>true,isSymbolicLink:()=>false,size:20};},
  readFileSync:() => JSON.stringify(input.manifest),
  readdirSync:() => {throw new Error('TRUSTED_MAC_PUBLISH');}
};
let currentAsset;
const crypto = {createHash:() => ({update(){}, digest:()=>currentAsset.digest.slice(7)})};
const fetch = async url => {
  downloads.push(url);
  currentAsset = input.assets.find(a=>a.browser_download_url === url);
  if (!currentAsset) throw new Error('Unexpected download');
  return {ok:true,body:[{length:currentAsset.size}]};
};
const github = {rest:{
  pulls:{get:async()=>data({state:'open',head:{sha:input.context.payload.pull_request?.head.sha},base:{ref:'main'}})},
  git:{
    getRef:async a => data({object:{type:'commit',sha:a.ref === 'tags/win-v1.10.0' ? input.historical : a.ref.startsWith('tags/mac-') ? input.native : 'b'.repeat(40)}}),
    getCommit:async a => {if(input.mode === 'mac_freeze') throw new Error('TRUSTED_MAC_FREEZE'); if(input.mode === 'windows_publish') throw new Error('TRUSTED_WINDOWS_PUBLISH'); return data({sha:a.commit_sha,tree:{sha:'tree'}});},
    getTree:async a => data({tree:a.tree_sha === 'tree' ? [{path:'.github',type:'tree',sha:'config'}] : [{path:'workflows',type:'tree',sha:'workflows'}]})
  },
  repos:{
    get:async()=>data({default_branch:'main'}),
    getRelease:async()=>data(input.release),
    listReleaseAssets:async()=>{},
    updateRelease:async a => {mutations.push(a);return data(a);},
    compareCommits:async()=>data({status:'ahead'}),
    getContent:async()=>data({type:'file',encoding:'base64',size:100,content:Buffer.from('public static let current = "1.2.0"\npublic static let build = "8"\n').toString('base64')}),
    getReleaseByTag:async a=>{if(a.tag.startsWith('mac-v')) return data(input.nativeRelease);throw new Error('VERIFIED_NATIVE_RUN');}
  },
  actions:{
    getWorkflowRun:async a=>{if(input.mode === 'native')return data(input.nativeRun);if(a.run_id !== input.run.id)throw notFound();return data(input.run);},
    listWorkflowRunArtifacts:async()=>data({total_count:input.artifacts.length,artifacts:input.artifacts}),
    getArtifact:async a=>data(input.artifacts.find(item=>item.id===a.artifact_id)),
    deleteArtifact:async a=>{mutations.push(a);},
    listJobsForWorkflowRun:async()=>data({total_count:2,jobs:[{name:'build',status:'completed',conclusion:'success',steps:[{name:'Build and verify Apple Silicon and Intel application',conclusion:'success'}]},{name:'publish',status:'completed',conclusion:'success',steps:[]}]})
  }
},paginate:async()=>input.assets};
const onlyBuiltins = name => {if(name==='fs')return fs;if(name==='crypto')return crypto;throw new Error('Unexpected module: '+name);};
const AsyncFunction=Object.getPrototypeOf(async function(){}).constructor;
(async()=>{
  try {await new AsyncFunction('github','context','core','require','process','fetch',input.script)(github,input.context,core,onlyBuiltins,{env:input.env},fetch);process.stdout.write(JSON.stringify({ok:true,outputs,mutations,downloads,messages}));}
  catch(error){process.stdout.write(JSON.stringify({ok:false,error:error.message,outputs,mutations,downloads,messages}));}
})();
"""


@unittest.skipUnless(shutil.which("node"), "Node executes the actual inline workflow scripts")
class WorkflowRepositoryCaseTests(unittest.TestCase):
    def setUp(self):
        self.retire = job_script("windows", "retire-stable-pr-test")
        if "function sameRepository(" not in self.retire:
            if os.environ.get("EVICT_REQUIRE_REPOSITORY_CASE_GATES") == "true":
                self.fail("The actual workflow source is missing its repository case guard")
            self.skipTest("Frozen beta uses main's workflow; verify-repository-case tests the actual PR workflow")

    def fixture(self, mode, script):
        return {
            "mode": mode, "script": script, "historical": HISTORICAL, "native": NATIVE,
            "context": {
                "repo": {"owner": "KRISHNABHUNIA", "repo": "eViCt-UnInStAlLeR"},
                "eventName": "pull_request", "ref": "refs/pull/50/merge", "runId": 321, "actor": "krishna",
                "payload": {"pull_request": {"number": 50, "head": {"sha": HEAD, "repo": {"full_name": MIXED}},
                    "base": {"ref": "main", "repo": {"full_name": REPOSITORY}}, "user": {"login": "krishna", "type": "User"}},
                    "sender": {"login": "krishna", "type": "User"}},
            },
            "env": {"GITHUB_REPOSITORY": "krishnabhunia/evict-uninstaller", "GITHUB_RUN_ATTEMPT": "1"},
        }

    def run_script(self, fixture):
        result = subprocess.run([shutil.which("node"), "-e", RUNNER], input=json.dumps(fixture),
                                capture_output=True, text=True, env=os.environ.copy(), timeout=20, check=True)
        self.assertEqual(result.stderr, "")
        return json.loads(result.stdout)

    def historical_fixture(self, *, draft=True):
        fixture = self.fixture("retire", self.retire)
        body = json.loads(re.search(r'const originalBody = (".*");', self.retire)[1])
        fixture["release"] = {"tag_name": "win-v1.10.0", "target_commitish": HISTORICAL,
            "prerelease": False, "draft": draft,
            "body": body + ("Evict retired stable reservation: windows 1.10.0\n" if draft else "")}
        fixture["assets"] = json.loads(re.search(r"const expected = (\[.*\]);", self.retire)[1])
        for asset in fixture["assets"]:
            asset.update(state="uploaded", browser_download_url=f"https://github.com/{MIXED}/releases/download/win-v1.10.0/{asset['name']}")
        return fixture

    def test_historical_retirement_accepts_mixed_repo_case_without_mutation(self):
        result = self.run_script(self.historical_fixture())
        self.assertTrue(result["ok"], result)
        self.assertEqual(result["mutations"], [])

    def test_historical_download_accepts_only_repo_case_variation(self):
        result = self.run_script(self.historical_fixture(draft=False))
        self.assertTrue(result["ok"], result)
        self.assertEqual(len(result["downloads"]), 6)
        self.assertEqual(len(result["mutations"]), 1)
        self.assertTrue(result["mutations"][0]["draft"])

    def test_historical_guard_rejects_different_or_non_ascii_repositories(self):
        for repo in ("someone/Evict-Uninstaller", "krishnabhunia/Other", "Krishnabhunia/Evict-Uninstaller", "krishnabhunia/Evict-Uninſtaller"):
            with self.subTest(repository=repo):
                fixture = self.historical_fixture()
                fixture["context"]["payload"]["pull_request"]["head"]["repo"]["full_name"] = repo
                result = self.run_script(fixture)
                self.assertFalse(result["ok"])
                self.assertEqual(result["mutations"], [])
                self.assertEqual(result["downloads"], [])

    def test_historical_url_keeps_host_route_tag_and_filename_exact(self):
        good = f"https://github.com/{MIXED}/releases/download/win-v1.10.0/Evict-1.10.0.zip"
        for bad in (good.replace("github.com", "GitHub.com"), good.replace("https:", "HTTPS:"),
                    good.replace("github.com", "github.com:443"), good.replace("/releases/", "/Releases/"),
                    good.replace("win-v", "WIN-v"), good.replace("Evict-1", "evict-1"),
                    good + "?download=1", good + "#file", good.replace("KrIsH", "KrIsH")):
            with self.subTest(url=bad):
                fixture = self.historical_fixture(draft=False)
                fixture["assets"][0]["browser_download_url"] = bad
                result = self.run_script(fixture)
                self.assertFalse(result["ok"], result)
                self.assertEqual(result["downloads"], [])
                self.assertEqual(result["mutations"], [])

    def test_historical_original_provenance_remains_byte_exact(self):
        fixture = self.historical_fixture()
        self.assertIn("https://github.com/krishnabhunia/evict-uninstaller/pull/12", fixture["release"]["body"])
        fixture["release"]["body"] = fixture["release"]["body"].replace("/evict-uninstaller/", "/Evict-Uninstaller/")
        result = self.run_script(fixture)
        self.assertFalse(result["ok"])
        self.assertIn("exact reviewed provenance", result["error"])

    def test_prepare_and_macos_plan_accept_mixed_case(self):
        for platform, job, step in (("windows", "prepare-beta", None), ("macos", "plan", "Select current platform source")):
            with self.subTest(platform=platform):
                fixture = self.fixture("prepare", job_script(platform, job, step))
                result = self.run_script(fixture)
                self.assertTrue(result["ok"], result)
                self.assertEqual(result["mutations"], [])
                if platform == "macos":
                    self.assertEqual(result["outputs"]["trusted"], "true")
                else:
                    self.assertEqual(result["outputs"]["source_sha"], HEAD)

    def test_macos_plan_does_not_trust_fork_or_unicode_name(self):
        for repo in ("someone/Evict-Uninstaller", "Krishnabhunia/Evict-Uninstaller"):
            fixture = self.fixture("plan", job_script("macos", "plan", "Select current platform source"))
            fixture["context"]["payload"]["pull_request"]["head"]["repo"]["full_name"] = repo
            result = self.run_script(fixture)
            self.assertTrue(result["ok"], result)
            self.assertEqual(result["outputs"]["trusted"], "false")

    def test_windows_freeze_and_publish_pass_mixed_case_trust_gates(self):
        for job, step, mode, expected in (
            ("freeze-beta", None, "windows_freeze", "TRUSTED_FREEZE"),
            ("publish", "Guard release channel, reviewed source and immutable tag", "windows_publish", "TRUSTED_WINDOWS_PUBLISH"),
        ):
            with self.subTest(job=job):
                fixture = self.fixture(mode, job_script("windows", job, step))
                fixture["env"].update(RELEASE_SOURCE=HEAD, RELEASE_VERSION="2.0.0-beta001", BETA_TAG_SOURCE=HEAD,
                                      RELEASE_CHANNEL="beta", RELEASE_PRERELEASE="true")
                result = self.run_script(fixture)
                self.assertEqual(result.get("error"), expected, result)
                self.assertEqual(result["mutations"], [])
                fixture["context"]["payload"]["pull_request"]["base"]["repo"]["full_name"] = "other/Evict-Uninstaller"
                self.assertNotEqual(self.run_script(fixture).get("error"), expected)

    def test_macos_freeze_and_publish_pass_mixed_case_trust_gates(self):
        for job, mode, expected in (("freeze", "mac_freeze", "TRUSTED_MAC_FREEZE"), ("publish", "mac_publish", "TRUSTED_MAC_PUBLISH")):
            with self.subTest(job=job):
                fixture = self.fixture(mode, job_script("macos", job))
                fixture["env"].update(EXPECTED_SOURCE=HEAD, EXPECTED_VERSION="1.3.0-beta001", EXPECTED_CORE="1.3.0",
                                      RELEASE_SOURCE=HEAD, RELEASE_VERSION="1.3.0-beta001", ORIGINAL_SOURCE=HEAD)
                fixture["manifest"] = {"plan": {"source_sha": HEAD, "version": "1.3.0-beta001", "core_version": "1.3.0",
                    "tag": "mac-v1.3.0-beta001", "channel": "beta", "prerelease": True, "notes": ["Keep update feeds working after repository case changes."],
                    "sync_date": datetime.now(timezone.utc).date().isoformat()}, "files": {"macos/Sources/EvictKit/Version.swift": "", "macos/CHANGELOG.md": ""}}
                result = self.run_script(fixture)
                self.assertEqual(result.get("error"), expected, result)
                fixture["context"]["payload"]["pull_request"]["head"]["repo"]["full_name"] = "other/Evict-Uninstaller"
                self.assertNotEqual(self.run_script(fixture).get("error"), expected)

    def cleanup_fixture(self):
        fixture = self.fixture("cleanup", job_script("windows", "cleanup-artifacts"))
        fixture["run"] = {"id": 321, "run_attempt": 1, "workflow_id": 456, "path": ".github/workflows/windows.yml",
            "repository": {"full_name": MIXED}, "head_repository": {"full_name": REPOSITORY}, "event": "pull_request",
            "actor": {"login": "krishna", "type": "User"}, "triggering_actor": {"login": "krishna", "type": "User"}}
        names = ["Evict_2.0.0-beta001", f"Evict-2.0.0-beta001-{HEAD}-windows", f"Evict-macOS-{HEAD}", f"Evict-2.0.0-beta001-{HEAD}-release-zip"]
        fixture["artifacts"] = [{"id": n, "name": name, "expired": False, "size_in_bytes": 100, "workflow_run": {"id": 321}} for n, name in enumerate(names, 1)]
        fixture["env"].update(FINAL_ARTIFACT=names[0], FINAL_ARTIFACT_ID="1", INTERNAL_WINDOWS=names[1], INTERNAL_MAC=names[2],
            INTERNAL_ZIP=names[3], GENERATED_ARTIFACT="", PACKAGE_RESULT="success", PUBLISH_REQUIRED="true", PUBLISH_RESULT="success", VERIFY_RESULT="success")
        return fixture

    def test_cleanup_recognizes_mixed_case_and_retains_final_download(self):
        result = self.run_script(self.cleanup_fixture())
        self.assertTrue(result["ok"], result)
        self.assertEqual([call["artifact_id"] for call in result["mutations"]], [2, 3, 4])

    def test_cleanup_never_deletes_for_foreign_run_or_malformed_case(self):
        for name in ("someone/Evict-Uninstaller", "Krishnabhunia/Evict-Uninstaller", "krishnabhunia/evict-uninſtaller"):
            with self.subTest(repository=name):
                fixture = self.cleanup_fixture()
                fixture["run"]["head_repository"]["full_name"] = name
                result = self.run_script(fixture)
                self.assertFalse(result["ok"], result)
                self.assertEqual(result["mutations"], [])

    def native_fixture(self):
        fixture = self.fixture("native", job_script("windows", "publish", "Guard release channel, reviewed source and immutable tag"))
        fixture["context"].update(eventName="push", ref="refs/heads/main", payload={})
        fixture["env"].update(RELEASE_SOURCE=HEAD, RELEASE_VERSION="2.0.0", RELEASE_CHANNEL="stable", RELEASE_PRERELEASE="false",
            MAC_VERSION="1.2.0", MAC_RELEASE_TAG="mac-v1.2.0", MAC_RELEASE_SOURCE=NATIVE, MAC_VERIFICATION_RUN="12345",
            MAC_SHA256="f" * 64, ASSET_SIZES=json.dumps({"Evict_2.0.0.dmg": 10}))
        fixture["nativeRelease"] = {"draft": False, "prerelease": False, "tag_name": "mac-v1.2.0", "published_at": "2026-01-01T01:00:00Z",
            "body": f"Built and tested release source: {NATIVE}\nOriginal source: {NATIVE}\nVerification run: https://github.com/{MIXED}/actions/runs/12345\n",
            "assets": [{"name": name, "state": "uploaded", "size": 10, "digest": "sha256:" + "f" * 64, "updated_at": "2026-01-01T01:00:00Z"}
                       for name in ("Evict-1.2.0-macOS-universal.dmg", "Evict-1.2.0-macOS-universal.dmg.sha256")]}
        fixture["nativeRun"] = {"status": "completed", "conclusion": "success", "head_sha": NATIVE, "path": ".github/workflows/macos.yml",
            "repository": {"full_name": MIXED}, "head_repository": {"full_name": REPOSITORY}, "event": "push",
            "created_at": "2026-01-01T00:00:00Z", "updated_at": "2026-01-01T02:00:00Z"}
        return fixture

    def test_native_proof_accepts_only_owner_repository_case(self):
        result = self.run_script(self.native_fixture())
        self.assertEqual(result.get("error"), "VERIFIED_NATIVE_RUN", result)
        self.assertEqual(result["mutations"], [])
        for old, new in (("github.com", "GitHub.com"), ("/actions/", "/Actions/"), ("/runs/12345", "/runs/12345?x=1"), (MIXED, "someone/Evict-Uninstaller")):
            with self.subTest(replacement=new):
                fixture = self.native_fixture()
                fixture["nativeRelease"]["body"] = fixture["nativeRelease"]["body"].replace(old, new)
                self.assertEqual(self.run_script(fixture).get("error"), "Unexpected native verification origin.")

    def test_native_run_rejects_wrong_repository_and_filename_case(self):
        fixture = self.native_fixture()
        fixture["nativeRun"]["head_repository"]["full_name"] = "someone/Evict-Uninstaller"
        self.assertIn("not completed", self.run_script(fixture)["error"])
        fixture = self.native_fixture()
        fixture["nativeRelease"]["assets"][0]["name"] = "evict-1.2.0-macOS-universal.dmg"
        self.assertIn("differs", self.run_script(fixture)["error"])


@unittest.skipUnless(shutil.which("pwsh"), "PowerShell URL gate is exercised on Windows CI")
class PowerShellRepositoryCaseTests(unittest.TestCase):
    def test_published_asset_url_only_folds_ascii_repository_letters(self):
        text = (ROOT / ".github/workflows/windows.yml").read_text(encoding="utf-8")
        match = re.search(r"          function Test-RepositoryUrl\(.*?\n          }", text, re.DOTALL)
        if not match:
            if os.environ.get("EVICT_REQUIRE_REPOSITORY_CASE_GATES") == "true":
                self.fail("The actual workflow source is missing its published-asset URL guard")
            self.skipTest("Frozen beta uses main's workflow; actual PR workflow is tested separately")
        helper = "\n".join(line[10:] for line in match[0].splitlines())
        path = "/releases/download/win-v2.0.0/Evict.exe"
        good = f"https://github.com/{MIXED}{path}"
        values = [good, good.replace(MIXED, REPOSITORY), good.replace("github.com", "GitHub.com"),
                  good.replace("win-v", "WIN-v"), good.replace("Evict.exe", "evict.exe"), good + "?x=1",
                  good.replace("/releases/", "/Releases/"), good.replace("KrIsH", "KrIsH")]
        probe = helper + "\n$cases = $env:EVICT_URL_CASES | ConvertFrom-Json\n@($cases | ForEach-Object { Test-RepositoryUrl $_ '" + REPOSITORY + "' '" + path + "' }) | ConvertTo-Json -Compress"
        env = os.environ.copy()
        env["EVICT_URL_CASES"] = json.dumps(values)
        result = subprocess.run([shutil.which("pwsh"), "-NoProfile", "-NonInteractive", "-Command", probe],
                                env=env, capture_output=True, text=True, timeout=20, check=True)
        self.assertEqual(json.loads(result.stdout), [True, True, False, False, False, False, False, False])


class CaseGateRequirementTests(unittest.TestCase):
    def check_missing_gate(self, required):
        case = WorkflowRepositoryCaseTests()
        with patch(__name__ + ".job_script", return_value="old reviewed workflow"), \
                patch.dict(os.environ, {"EVICT_REQUIRE_REPOSITORY_CASE_GATES": required}):
            case.setUp()

    def test_actual_workflow_cannot_skip_a_missing_guard(self):
        with self.assertRaisesRegex(AssertionError, "missing its repository case guard"):
            self.check_missing_gate("true")

    def test_frozen_workflow_can_skip_a_guard_not_yet_on_main(self):
        with self.assertRaises(unittest.SkipTest):
            self.check_missing_gate("false")


if __name__ == "__main__":
    unittest.main()
