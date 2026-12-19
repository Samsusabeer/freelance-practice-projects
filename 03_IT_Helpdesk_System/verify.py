import app as helpdesk
import sqlite3
from contextlib import contextmanager

@contextmanager
def managed_connection(*args, **kwargs):
    conn = sqlite3.connect(*args, **kwargs)
    try:
        with conn:
            yield conn
    finally:
        conn.close()
import tempfile
import csv
import io
from pathlib import Path

passed = 0
total = 0

def check(name, result):
    global passed, total
    total += 1
    passed += int(bool(result))
    print(f"{name}: {'PASS' if result else 'FAIL'}")

original_db = Path(helpdesk.DB).resolve()

with tempfile.TemporaryDirectory() as folder:
    test_db = Path(folder) / "test_helpdesk.db"

    with managed_connection(
        original_db.as_uri() + "?mode=ro", uri=True
    ) as conn:
        schema = conn.execute(
            "SELECT sql FROM sqlite_master WHERE name='tickets'"
        ).fetchone()[0]

    with managed_connection(test_db) as conn:
        conn.execute(schema)

    helpdesk.DB = test_db

    conn = helpdesk.database()
    actual_db = Path(
        conn.execute("PRAGMA database_list").fetchone()[2]
    ).resolve()
    conn.close()

    assert actual_db == test_db.resolve(), "Unsafe test database"

    helpdesk.app.config["TESTING"] = True
    client = helpdesk.app.test_client()

    def count():
        with managed_connection(test_db) as conn:
            return conn.execute(
                "SELECT COUNT(*) FROM tickets"
            ).fetchone()[0]

    def status():
        with managed_connection(test_db) as conn:
            return conn.execute(
                "SELECT status FROM tickets WHERE id=1"
            ).fetchone()[0]

    response = client.get("/")
    check("Dashboard loading", response.status_code == 200)

    with client.session_transaction() as session:
        token = session["csrf"]

    data = {
        "csrf": token,
        "requester": "Test User",
        "subject": "Printer issue",
        "description": "Automated testing",
        "priority": "High"
    }

    response = client.post("/tickets", data=data)
    check("Ticket creation",
          response.status_code in (302, 303) and count() == 1)

    client.post("/tickets", data=dict(data, requester=""))
    check("Required field validation", count() == 1)

    client.post("/tickets", data=dict(data, priority="Unknown"))
    check("Priority validation", count() == 1)

    response = client.post("/tickets", data=dict(data, csrf="wrong"))
    check("CSRF protection",
          response.status_code == 403 and count() == 1)

    response = client.get("/tickets/1/edit")
    check("Edit page", response.status_code == 200)

    response = client.post(
        "/tickets/1/edit",
        data=dict(data, status="In Progress")
    )
    check("In Progress update", status() == "In Progress")

    client.post(
        "/tickets/1/edit",
        data=dict(data, status="Resolved")
    )
    check("Resolved update", status() == "Resolved")

    client.post(
        "/tickets/1/edit",
        data=dict(data, status="Unknown")
    )
    check("Status validation", status() == "Resolved")

    response = client.get("/tickets/999/edit")
    check("Missing ticket handling", response.status_code == 404)

    response = client.get("/tickets/export")
    check("CSV download",
          response.status_code == 200 and
          "attachment" in response.headers.get(
              "Content-Disposition", ""
          ))

    rows = list(csv.DictReader(
        io.StringIO(response.data.decode("utf-8-sig"))
    ))
    check("CSV content",
          len(rows) == 1 and rows[0]["Status"] == "Resolved")

    with managed_connection(test_db) as conn:
        integrity = conn.execute(
            "PRAGMA integrity_check"
        ).fetchone()[0]

    check("Database integrity", integrity == "ok")

print("-" * 40)
print(f"TOTAL: {passed}/{total} PASS")
raise SystemExit(0 if passed == total else 1)

