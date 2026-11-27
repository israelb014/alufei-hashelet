#!/bin/bash
# Usage: tools/setup.sh ; unpacks TextMesh Pro's essential resources (batch mode cannot import a .unitypackage), then runs Setup.
cd "$(dirname "$0")/.."
if [ ! -d "Assets/TextMesh Pro" ]; then
python3 - <<'P'
import tarfile, os, glob
pkg = glob.glob('Library/PackageCache/com.unity.ugui*/Package Resources/TMP Essential Resources.unitypackage')[0]
t = tarfile.open(pkg, 'r:gz'); items = {}
for m in t.getmembers():
    p = m.name.split('/')
    if len(p) >= 2 and p[-1] in ('asset', 'asset.meta', 'pathname'): items.setdefault(p[-2], {})[p[-1]] = m
for g, d in items.items():
    if 'pathname' not in d: continue
    path = t.extractfile(d['pathname']).read().decode().split('\n')[0].strip()
    if 'asset' in d:
        os.makedirs(os.path.dirname(path), exist_ok=True); open(path, 'wb').write(t.extractfile(d['asset']).read())
    else:
        os.makedirs(path, exist_ok=True)
    if 'asset.meta' in d: open(path + '.meta', 'wb').write(t.extractfile(d['asset.meta']).read())
P
fi
exec tools/run.sh Setup Setup
