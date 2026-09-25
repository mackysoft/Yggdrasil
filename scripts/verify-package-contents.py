#!/usr/bin/env python3
"""Check the distributable package set and its public dependency boundary."""

import pathlib
import sys
import xml.etree.ElementTree as ET
import zipfile


def main():
    if len(sys.argv) != 4:
        raise ValueError("Usage: verify-package-contents.py <directory> <version> <repository-commit>")
    directory = pathlib.Path(sys.argv[1])
    version, commit = sys.argv[2:]
    central_versions = ET.parse(pathlib.Path(__file__).resolve().parents[1] / "Directory.Packages.props")
    message_pack = central_versions.find(".//PackageVersion[@Include='MessagePack']")
    if message_pack is None:
        raise ValueError("The configured MessagePack dependency version is missing.")
    expected = {
        "MackySoft.Yggdrasil": {},
        "MackySoft.Yggdrasil.Editing": {"MackySoft.Yggdrasil": version},
        "MackySoft.Yggdrasil.Persistence.MessagePack": {
            "MackySoft.Yggdrasil": version,
            "MessagePack": message_pack.get("Version"),
        },
    }
    if {p.name for p in directory.glob("*.nupkg")} != {f"{name}.{version}.nupkg" for name in expected}:
        raise ValueError("The output must contain exactly the three Yggdrasil packages at the configured version.")

    for name, dependencies in expected.items():
        with zipfile.ZipFile(directory / f"{name}.{version}.nupkg") as package:
            required = {
                f"{name}.nuspec", "README.md", "LICENSE",
                f"lib/netstandard2.1/{name}.dll", f"lib/netstandard2.1/{name}.xml",
            }
            if not required.issubset(package.namelist()):
                raise ValueError(f"{name} is missing package contents: {required - set(package.namelist())}")
            root = ET.fromstring(package.read(f"{name}.nuspec"))
            metadata = root.find("{*}metadata")
            if metadata is None:
                raise ValueError(f"{name} has no package metadata.")
            for field, value in {"id": name, "version": version, "license": "MIT", "readme": "README.md"}.items():
                if metadata.findtext(f"{{*}}{field}") != value:
                    raise ValueError(f"{name}: unexpected {field}.")
            repository = metadata.find("{*}repository")
            if repository is None or repository.get("url") != "https://github.com/mackysoft/Yggdrasil" or repository.get("type") != "git":
                raise ValueError(f"{name}: incorrect repository metadata.")
            if commit and repository.get("commit") != commit:
                raise ValueError(f"{name}: repository commit does not match {commit}.")
            actual = {item.get("id"): item.get("version") for item in metadata.findall(".//{*}dependency")}
            if actual != dependencies:
                raise ValueError(f"{name}: expected dependencies {dependencies}, found {actual}.")
            if "MIT License" not in package.read("LICENSE").decode("utf-8"):
                raise ValueError(f"{name}: missing MIT license text.")
        print(f"package: {name} {version}")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, OSError, zipfile.BadZipFile, ET.ParseError) as error:
        print(f"package verification failed: {error}", file=sys.stderr)
        sys.exit(1)
