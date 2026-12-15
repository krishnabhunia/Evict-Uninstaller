"""Repository casing never changes the identity of another URL component."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from github_repository import ascii_lower, repository_url_matches, same_repository


class RepositoryIdentityTests(unittest.TestCase):
    def test_folding_changes_only_ascii_uppercase_letters(self):
        self.assertEqual("abcxyzKİıſ", ascii_lower("ABCXYZKİıſ"))

    def test_mixed_ascii_repository_case_is_symmetric(self):
        names = ("krishnabhunia/evict-uninstaller", "krishnabhunia/Evict-Uninstaller", "KRISHNABHUNIA/EVICT-UNINSTALLER")
        for first in names:
            for second in names:
                with self.subTest(first=first, second=second):
                    self.assertTrue(same_repository(first, second))

    def test_different_and_invalid_repository_names_stay_different(self):
        for actual in (
            None, 12, "", "krishnabhunia", "/krishnabhunia/evict-uninstaller", "krishnabhunia/evict-uninstaller/",
            "other/evict-uninstaller", "krishnabhunia/evict", "Krishnabhunia/evict-uninstaller",
            "kriſhnabhunia/evict-uninstaller", "krishnabhunia/evıct-uninstaller",
        ):
            with self.subTest(actual=actual):
                self.assertFalse(same_repository(actual, "krishnabhunia/Evict-Uninstaller"))

    def test_api_and_web_urls_fold_only_repository_names(self):
        for api, prefix in ((False, "https://github.com/"), (True, "https://api.github.com/repos/")):
            suffix = "/releases/download/win-v1.2.3/Evict.exe"
            original = prefix + "KrIsHnAbHuNiA/eViCt-UnInStAlLeR" + suffix
            self.assertTrue(repository_url_matches(original, "krishnabhunia/Evict-Uninstaller", suffix, api=api))
            for url in (original.replace("https://", "HTTPS://"), original.replace("github.com", "GITHUB.COM"),
                        original.replace("/releases/", "/Releases/"), original.replace("Evict.exe", "evict.exe"),
                        original + "?", original + "#", original.replace("KrIsHnAbHuNiA", "Krishnabhunia"), None):
                with self.subTest(api=api, url=url):
                    self.assertFalse(repository_url_matches(url, "krishnabhunia/Evict-Uninstaller", suffix, api=api))


if __name__ == "__main__":
    unittest.main()
