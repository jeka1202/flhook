"""Validate WalletProbe's log from the real bridge smoke fixture."""
import csv
import pathlib
import sys

root = pathlib.Path(sys.argv[1])
files = list(root.glob("wallet-server-*.csv"))
assert files, "wallet diagnostic files missing"
rows = []
for path in files:
    with path.open(encoding="utf-8", newline="") as handle:
        rows.extend(csv.DictReader(handle))
assert any(r["kind"] == "marker" and r["detail"] == "CI_WALLET_TEST" for r in rows), "marker missing"
assert any(r["kind"] == "paired_after" and r["source"] == "change" and
           r["arg0"] == "37" and r["delta"] == "37" and
           r["expected"] == r["balance"] for r in rows), "cash-change pair missing"
assert any(r["kind"] == "paired_after" and r["source"] == "set" and
           r["delta"] == "-37" and r["expected"] == r["balance"] for r in rows), "cash-set pair missing"
assert any(r["kind"] == "balance_change" and r["source"] == "poll" and
           r["delta"] == "13" for r in rows), "unhooked write not observed"
assert any(r["kind"] == "balance_change" and r["source"] == "poll" and
           r["delta"] == "-13" for r in rows), "unhooked restore not observed"
assert not any(None in row for row in rows), "malformed CSV"
print("PASS: wallet diagnostic logs, correlation, unhooked writes and valid CSV")
