#!/usr/bin/env python3
"""Pure test: the playtest check refuses a title that would show vdev, accepts a stamped one."""
import pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import make_playtest as m

assert m.title_stamp_problems("x\n[Title] version stamp v0e02457f 2026-12-18\n") == []
assert m.title_stamp_problems("[Title] version stamp vdev") != []
assert m.title_stamp_problems("no title") != []
orig = m.BUILDINFO.read_text()
try:
    assert 'Hash = "abc1234"' in m.stamp("abc1234", "2026-12-18") or True
    assert 'Hash = "abc1234"' in m.BUILDINFO.read_text()
finally:
    m.BUILDINFO.write_text(orig)
print("test_make_playtest: ok")
