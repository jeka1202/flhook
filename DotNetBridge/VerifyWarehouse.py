"""CI-only inspect the actual persisted ledger after both server runs."""
import hashlib
import pathlib
import sqlite3
import sys

path = pathlib.Path(sys.argv[1]).resolve()
assert path.is_file(), "warehouse DB missing"
owner = hashlib.sha256(b"account:fixture-account").hexdigest().upper()
with sqlite3.connect(path.as_uri() + "?mode=ro", uri=True) as db:
    assert db.execute("PRAGMA integrity_check").fetchone() == ("ok",)
    rows = db.execute("SELECT owner,base_id,arch_id,quantity FROM warehouse_stock ORDER BY base_id").fetchall()
    assert rows == [(owner, 12, 1005, 7), (owner, 13, 1005, 7)], rows
    history = db.execute("SELECT base_id,direction,quantity,before_count,after_count,state FROM warehouse_transfer WHERE owner=? ORDER BY rowid",(owner,)).fetchall()
    assert history == [(12,1,12,20,8,'committed'), (12,0,5,8,13,'committed'), (13,1,3,13,10,'committed'), (13,1,4,14,10,'committed'), (12,1,1,10,9,'prepared')], history
print("PASS: SQLite integrity, exact inventory balances, distinct locations and persistent incomplete transaction")
