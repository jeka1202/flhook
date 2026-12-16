"""Validate live mock-bridge shadow ledger and rank diagnostics (not a game test)."""
import csv
import hashlib
import pathlib
import sys

root = pathlib.Path(sys.argv[1])
journal = root / "shadow-v02.journal"
lines = journal.read_text(encoding="ascii").splitlines()
assert lines[0] == "WALLET-SHADOW-2"
assert len(lines) > 2
chain = "0" * 64
kinds = set()
for seq, line in enumerate(lines[1:], 1):
    parts = line.split("|")
    assert len(parts) == 10 and int(parts[0]) == seq and parts[8] == chain
    assert hashlib.sha256("|".join(parts[:9]).encode()).hexdigest() == parts[9]
    chain = parts[9]
    kinds.add(parts[3])
    assert parts[3] != "quarantine"
    assert int(parts[7]) - int(parts[5]) == 5_000_000_000
assert "init" in kinds and "live" in kinds, kinds
rows = []
for path in root.glob("rank-20*.csv"):
    with path.open(encoding="utf-8", newline="") as f:
        rows.extend(csv.DictReader(f))
assert rows, "no rank diagnostics"
assert any(r["native_rank"] and r["native_money_to_next_rank"] == "12345"
           and r["native_asset_value"] == "3456.5"
           and int(r["shadow_test_balance"]) > 2**32 for r in rows)
assert all(int(r["shadow_test_balance"]) - int(r["native_cash"]) == 5_000_000_000
           for r in rows if r["shadow_test_balance"] and r["state"] == "shadow_only")
assert list(root.glob("rank-config-*.csv")), "rank config diagnostic missing"
print("PASS: mock-server shadow balances beyond UInt32, durable chain and raw rank/asset values")
