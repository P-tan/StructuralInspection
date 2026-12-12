"""Apply an explicitly chosen package version. No tags, approvals or publishing."""
import argparse
import re

import validate


def set_version(target):
    current = validate.version()
    core, _ = validate.validate_version(target)
    # The SDK also builds consumers and the generator with the full numeric version.
    validate.require(max(core) <= 65534, "Each .NET assembly version component must be below 65535")
    if target == current:
        return
    validate.require(validate.precedence(target) > validate.precedence(current),
                     "Version must advance from " + current)

    props = validate.ROOT / "Directory.Build.props"
    changelog = validate.ROOT / "CHANGELOG.md"
    # Preserve formatting and CRLF in both files. Check both edits before writing.
    xml = props.read_bytes()
    old = f"<Version>{current}</Version>".encode()
    validate.require(xml.count(old) == 1, "Expected one literal Version in Directory.Build.props")
    notes = changelog.read_bytes()
    headings = re.findall(rb"^## (.+?)\r?$", notes, re.M)
    validate.require(headings[:2] == ["未リリース".encode(), current.encode()],
                     "Expected unreleased notes followed by " + current)
    validate.require(target.encode() not in headings, "Version already in changelog")
    marker = "## 未リリース".encode()
    newline = b"\r\n" if b"\r\n" in notes else b"\n"
    next_notes = re.sub(rb"^" + marker + rb"(?=\r?$)", marker + newline * 2 + b"## " + target.encode(),
                        notes, count=1, flags=re.M)
    changelog.write_bytes(next_notes)
    try:
        props.write_bytes(xml.replace(old, f"<Version>{target}</Version>".encode()))
    except OSError:
        changelog.write_bytes(notes)
        raise


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("version", help="Canonical NuGet SemVer")
    set_version(parser.parse_args().version)
