"""Compare GitHub repository names without changing any other URL component."""
from __future__ import annotations

import re

_ASCII_LOWER = str.maketrans("ABCDEFGHIJKLMNOPQRSTUVWXYZ", "abcdefghijklmnopqrstuvwxyz")
_REPOSITORY = re.compile(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\Z")


def ascii_lower(value: str) -> str:
    """Fold A-Z only; Unicode look-alike letters keep their original identity."""
    return value.translate(_ASCII_LOWER)


def same_repository(actual: object, expected: str) -> bool:
    """Match one owner/repository identity using GitHub's ASCII name casing."""
    return (
        isinstance(actual, str)
        and _REPOSITORY.fullmatch(actual) is not None
        and _REPOSITORY.fullmatch(expected) is not None
        and ascii_lower(actual) == ascii_lower(expected)
    )


def repository_url_matches(url: object, repository: str, suffix: str, *, api: bool = False) -> bool:
    """Keep the scheme, host and suffix exact; fold only owner/repository A-Z.

    Match the original URL text, without URL normalization or percent decoding.
    The suffix includes its leading slash and any explicitly permitted query.
    """
    if not isinstance(url, str) or _REPOSITORY.fullmatch(repository) is None:
        return False
    prefix = "https://api.github.com/repos/" if api else "https://github.com/"
    return re.fullmatch(
        re.escape(prefix) + "(?ai:" + re.escape(repository) + ")" + re.escape(suffix), url
    ) is not None
