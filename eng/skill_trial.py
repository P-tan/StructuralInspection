"""Stage only the release candidate's Skill and a neutral task for a fresh agent."""
import hashlib
from pathlib import Path
import subprocess
import sys
import xml.etree.ElementTree as ET
from zipfile import ZipFile

import validate


def stage(package, destination, commit):
    with ZipFile(package) as archive:
        metadata = ET.fromstring(archive.read(validate.ID + ".nuspec")).find("./{*}metadata")
        validate.require(metadata is not None and metadata.findtext("{*}id") == validate.ID and
                         metadata.findtext("{*}version") == validate.version(), "Unexpected package ID or version")
        repository = metadata.find("{*}repository")
        validate.require(repository is not None and repository.get("commit") == commit,
                         "Rebuild the package from the current commit")
        validate.validate_skill(archive)
        task = (validate.ROOT / "eng/skill-evaluation/first-use.txt").read_bytes()
        destination.mkdir()
        (destination / "task.txt").write_bytes(task)
        for name in sorted(validate.SKILL_FILES):
            document = destination / name
            document.parent.mkdir(parents=True, exist_ok=True)
            document.write_bytes(archive.read(name))


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Usage: python3 eng/skill_trial.py <new-directory>")
    validate.require(not subprocess.check_output(["git", "status", "--porcelain"], cwd=validate.ROOT),
                     "Use a clean checkout of the candidate")
    sha = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=validate.ROOT, text=True).strip()
    candidate = validate.ROOT / "artifacts" / f"{validate.ID}.{validate.version()}.nupkg"
    stage(candidate, Path(sys.argv[1]), sha)
    print(f"Staged only. Independent evaluation pending. commit={sha} version={validate.version()} "
          f"package_sha256={hashlib.sha256(candidate.read_bytes()).hexdigest()}")
