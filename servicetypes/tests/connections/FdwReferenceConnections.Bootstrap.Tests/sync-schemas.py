#!/usr/bin/env python3
"""Makes the three bootstrap copies of the hosts' configurationSchema.json equal the hosts' files (FDW-7275).

    python3 sync-schemas.py <reference-api file> <reference-etl file> <reference-scheduler file>            writes Schemas/reference-{api,etl,scheduler}.configurationSchema.json
    python3 sync-schemas.py --check <reference-api file> <reference-etl file> <reference-scheduler file>    writes nothing; exit 1 and name the first differing container when a copy is not its host's file

The three paths are required, in that order: nothing here guesses where the hosts' checkouts are (a worktree's files are the ones a merge is about to publish).

A copy IS its host's file, byte for byte, with one difference: the Server of each connection is published as "sql.invalid", whatever the host holds, because this folder is mirrored to GitHub and
nothing here connects (ShippedSchemasBootstrapTests). No address is written in this script or compared against: the values to publish are read from the host's own connections.
tools/schema_drift.py of fdw-anatomy runs this with --check on the hosts' files it reads, at the merges that touch a host schema.
"""
import json, pathlib, sys

PUBLISHED = "sql.invalid"
NAMES = ("reference-api", "reference-etl", "reference-scheduler")
SCHEMAS = pathlib.Path(__file__).resolve().parent / "Schemas"


def published(raw):
    """The host's file with the Server of each connection that states one set to "sql.invalid", the rest of the bytes as they are."""
    text = raw.decode("utf-8")
    bom = text.startswith("﻿")
    text = text.lstrip("﻿")
    servers = {c["Configuration"]["Server"] for c in json.loads(text)["ConfigurationSchema"]["Connections"] if isinstance(c.get("Configuration", {}).get("Server"), str)}
    for server in servers:
        text = text.replace(f'"Server": "{server}"', f'"Server": "{PUBLISHED}"')
    return ("﻿" if bom else "") + text


def containers(raw):
    found = {}
    for store in json.loads(raw.decode("utf-8").lstrip("﻿"))["ConfigurationSchema"]["DataStores"]:
        for path in store["Paths"]:
            for container in path["Containers"]:
                found[(store["Name"], path["Name"], container["Name"])] = container
    return found


def main(argv):
    check = "--check" in argv
    paths = [a for a in argv if a != "--check"]
    if len(paths) != len(NAMES):
        sys.exit(__doc__)
    bad = 0
    for host, source in zip(NAMES, paths):
        expected = published(pathlib.Path(source).read_bytes()).encode("utf-8")
        copy = SCHEMAS / f"{host}.configurationSchema.json"
        current = copy.read_bytes() if copy.exists() else b""
        if current == expected:
            print(f"{host}: the copy equals the host's file")
            continue
        bad += 1
        if not check:
            copy.write_bytes(expected)
            print(f"{host}: written ({len(expected)} bytes)")
            continue
        want, have = containers(expected), (containers(current) if current else {})
        differing = [key for key in sorted(want) if key not in have or have[key] != want[key]] or sorted(set(have) - set(want))
        first = ".".join(differing[0]) if differing else "outside the containers"
        print(f"{host}: the copy differs from the host's file; first difference: {first}")
    if bad and check:
        print("run: python3 " + str(pathlib.Path(__file__).resolve()) + " " + " ".join(paths))
    sys.exit(1 if bad and check else 0)


main(sys.argv[1:])
