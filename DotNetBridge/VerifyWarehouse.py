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
    rows = db.execute("SELECT owner,base_id,arch_id,quantity FROM warehouse_stock ORDER BY base_id,arch_id").fetchall()
    assert rows == [(owner, 12, 1005, 506), (owner, 12, 1006, 1), (owner, 12, 1007, 1), (owner, 12, 1008, 1), (owner, 12, 1009, 1), (owner, 13, 1005, 7)], rows
    history = db.execute("SELECT base_id,direction,quantity,before_count,after_count,state FROM warehouse_transfer WHERE owner=? ORDER BY rowid",(owner,)).fetchall()
    assert history == [(12,1,12,20,8,'committed'), (12,0,5,8,13,'committed'), (13,1,3,13,10,'committed'), (13,1,4,14,10,'committed'), (12,0,1,10,11,'committed'), (12,1,1,11,10,'committed'), (12,1,1,10,9,'prepared')], history
    categories = db.execute("SELECT arch_id,category FROM warehouse_stock WHERE base_id=12 ORDER BY arch_id").fetchall()
    assert categories == [(1005,0),(1006,1),(1007,2),(1008,3),(1009,4)], categories
    direct = db.execute("SELECT arch_id,quantity,category,before_cash-after_cash,state FROM warehouse_purchase ORDER BY rowid").fetchall()
    assert direct == [(1005,500,0,12500,'committed'),(1006,2,1,50,'committed'),(1007,2,2,50,'committed'),(1008,2,3,50,'committed'),(1009,2,4,50,'committed')], direct
    sales = db.execute("SELECT arch_id,quantity,category,after_cash-before_cash,state FROM warehouse_sale ORDER BY rowid").fetchall()
    assert sales == [(1005,1,0,25,'committed'),(1006,1,1,12,'committed'),(1007,1,2,12,'committed'),(1008,1,3,12,'committed'),(1009,1,4,12,'committed')], sales
print("PASS: SQLite integrity, exact inventory balances, distinct locations and persistent incomplete transaction")
