import sqlite3
import secrets
from pathlib import Path
from flask import Flask, render_template, request, redirect, url_for, session, abort

app = Flask(__name__)
app.secret_key = secrets.token_hex(32)

DB = Path(__file__).parent / "helpdesk.db"

def database():
    conn = sqlite3.connect(DB)
    conn.row_factory = sqlite3.Row
    return conn

@app.get("/")
def index():
    session.setdefault("csrf", secrets.token_hex(32))

    conn = database()
    tickets = conn.execute(
        "SELECT * FROM tickets ORDER BY id DESC"
    ).fetchall()
    conn.close()

    stats = {
        "total": len(tickets),
        "open": sum(t["status"] == "Open" for t in tickets),
        "progress": sum(t["status"] == "In Progress" for t in tickets),
        "resolved": sum(t["status"] == "Resolved" for t in tickets)
    }

    return render_template("index.html", tickets=tickets, stats=stats)

@app.post("/tickets")
def create_ticket():
    if not secrets.compare_digest(
        request.form.get("csrf", ""), session.get("csrf", "missing")
    ):
        abort(403)

    requester = request.form.get("requester", "").strip()
    subject = request.form.get("subject", "").strip()
    description = request.form.get("description", "").strip()
    priority = request.form.get("priority", "")

    if not requester or not subject or not description:
        abort(400, "All fields are required.")

    if len(requester) > 100 or len(subject) > 150 or len(description) > 2000:
        abort(400, "Input is too long.")

    if priority not in ("Low", "Medium", "High", "Critical"):
        abort(400, "Invalid priority.")

    conn = database()

    with conn:
        conn.execute("""
            INSERT INTO tickets
            (requester, subject, description, priority)
            VALUES (?, ?, ?, ?)
        """, (requester, subject, description, priority))

    conn.close()

    return redirect(url_for("index"))

@app.route("/tickets/<int:ticket_id>/edit", methods=["GET", "POST"])
def edit_ticket(ticket_id):
    session.setdefault("csrf", secrets.token_hex(32))
    conn = database()

    try:
        ticket = conn.execute(
            "SELECT * FROM tickets WHERE id = ?", (ticket_id,)
        ).fetchone()

        if ticket is None:
            abort(404)

        if request.method == "POST":
            if not secrets.compare_digest(
                request.form.get("csrf", ""), session["csrf"]
            ):
                abort(403)

            requester = request.form.get("requester", "").strip()
            subject = request.form.get("subject", "").strip()
            description = request.form.get("description", "").strip()
            priority = request.form.get("priority", "")
            status = request.form.get("status", "")

            if not requester or not subject or not description:
                abort(400)

            if len(requester) > 100 or len(subject) > 150 or len(description) > 2000:
                abort(400)

            if priority not in ("Low", "Medium", "High", "Critical"):
                abort(400)

            if status not in ("Open", "In Progress", "Resolved"):
                abort(400)

            with conn:
                conn.execute("""
                    UPDATE tickets
                    SET requester=?, subject=?, description=?,
                        priority=?, status=?, updated_at=CURRENT_TIMESTAMP
                    WHERE id=?
                """, (requester, subject, description, priority, status, ticket_id))

            return redirect(url_for("index"))

        return render_template("edit.html", ticket=ticket)

    finally:
        conn.close()

@app.route("/tickets/export")
def export_tickets():
    import csv
    import io
    from flask import Response

    conn = database()
    try:
        tickets = conn.execute(
            "SELECT * FROM tickets ORDER BY id"
        ).fetchall()
    finally:
        conn.close()

    output = io.StringIO()
    writer = csv.writer(output)

    columns = [
        "id", "requester", "subject",
        "description", "priority", "status",
        "created_at", "updated_at"
    ]

    writer.writerow([
        "ID", "Requester", "Subject",
        "Description", "Priority", "Status",
        "Created At", "Updated At"
    ])

    def safe_value(value):
        if isinstance(value, str):
            if value.lstrip().startswith(("=", "+", "-", "@")) or value.startswith(("\t", "\r", "\n")):
                return "'" + value
        return value

    for ticket in tickets:
        writer.writerow([
            safe_value(ticket[c]) for c in columns
        ])

    return Response(
        output.getvalue().encode("utf-8-sig"),
        mimetype="text/csv",
        headers={
            "Content-Disposition":
                "attachment; filename=helpdesk_tickets.csv"
        }
    )


if __name__ == "__main__":
    app.run(host="127.0.0.1", port=5055, debug=False)


