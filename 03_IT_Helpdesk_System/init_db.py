import sqlite3
from pathlib import Path

DB = Path(__file__).parent / "helpdesk.db"

with sqlite3.connect(DB) as conn:
    conn.execute("""
        CREATE TABLE IF NOT EXISTS tickets (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            requester TEXT NOT NULL,
            subject TEXT NOT NULL,
            description TEXT NOT NULL,
            priority TEXT NOT NULL DEFAULT 'Medium'
                CHECK(priority IN ('Low', 'Medium', 'High', 'Critical')),
            status TEXT NOT NULL DEFAULT 'Open'
                CHECK(status IN ('Open', 'In Progress', 'Resolved')),
            created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
            updated_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
        )
    """)

    print("Database:", DB.name)
    print("Integrity:", conn.execute("PRAGMA integrity_check").fetchone()[0])
    print("Ticket count:", conn.execute("SELECT COUNT(*) FROM tickets").fetchone()[0])

print("Database setup completed successfully!")
