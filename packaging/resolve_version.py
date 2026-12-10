#!/usr/bin/env python3
"""Map a release tag to the plugin version and prerelease flag.

usage: resolve_version.py TAG     prints "VERSION PRERELEASE", for example "0.2.0.31 true"

Jellyfin versions are four numbers, so the last one encodes the stage and always sorts
alpha < beta < stable within one X.Y.Z:
  vX.Y.Z-alpha.N  -> X.Y.Z.N        (N 1..29)
  vX.Y.Z-beta.N   -> X.Y.Z.(30+N)   (N 1..69)
  vX.Y.Z          -> X.Y.Z.100
(v0.1.0 was released as 0.1.0.0 before this scheme; every later version sorts above it.)
"""
import re
import sys

TAG = re.compile(r"^v(\d+)\.(\d+)\.(\d+)(?:-(alpha|beta)\.(\d+))?$")


def resolve(tag):
    m = TAG.match(tag)
    if not m:
        raise ValueError(f"not a release tag: {tag}")
    x, y, z, stage, n = m.groups()
    base = f"{int(x)}.{int(y)}.{int(z)}"
    if stage is None:
        return f"{base}.100", False
    n = int(n)
    if stage == "alpha" and 1 <= n <= 29:
        return f"{base}.{n}", True
    if stage == "beta" and 1 <= n <= 69:
        return f"{base}.{30 + n}", True
    raise ValueError(f"counter out of range: {tag}")


if __name__ == "__main__":
    version, pre = resolve(sys.argv[1])
    print(version, str(pre).lower())
