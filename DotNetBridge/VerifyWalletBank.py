"""Validate the actual durable bank journal produced by native bridge smoke tests."""
import hashlib
import pathlib
import sys

lines = pathlib.Path(sys.argv[1]).read_text(encoding="ascii").splitlines()
assert lines[0] == "WALLET-BANK-1"
chain = "0" * 64
balances = {}
pending = {}
used = set()
commits = 0
for i, line in enumerate(lines[1:], 1):
    a = line.split("|")
    assert len(a) == 15 and int(a[0]) == i and a[13] == chain
    assert hashlib.sha256("|".join(a[:14]).encode("ascii")).hexdigest() == a[14]
    chain = a[14]
    kind, tx, key = a[2:5]
    amount, before, after, old, new = map(int, a[7:12])
    assert 0 < amount <= 2147483647
    assert 0 <= before <= 2147483647 and 0 <= after <= 2147483647
    assert 0 <= old <= 2**64 - 1 and 0 <= new <= 2**64 - 1
    assert old == balances.get(key, 0)
    if a[6] == "deposit":
        assert before - after == new - old == amount
    else:
        assert a[6] == "withdraw" and after - before == old - new == amount
    if kind == "prepare":
        assert tx not in used and key not in pending
        used.add(tx)
        pending[key] = a[3:12]
    elif kind == "commit":
        assert pending.pop(key) == a[3:12]
        balances[key] = new
        commits += 1
    else:
        raise AssertionError("unexpected resolution")
assert commits == 6 and len(used) == 7
assert len(balances) == 1 and list(balances.values()) == [6442451006]
assert len(pending) == 1
p = next(iter(pending.values()))
assert p[3] == "deposit" and p[4:9] == ["20", "1000", "980", "6442451006", "6442451026"]
print("PASS: independently verified UInt64 bank journal, six exact commits, failed native save pending and no restart replay")
