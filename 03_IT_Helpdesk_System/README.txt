IT HELPDESK MANAGEMENT SYSTEM
Version 1.0 - Portfolio Demo

TECHNOLOGIES
- Python
- Flask
- SQLite
- HTML, CSS and JavaScript

FEATURES
- Responsive dashboard
- Create and edit tickets
- Priority management
- Status management
- Ticket search and filters
- CSV export
- Input validation
- CSRF protection

INSTALLATION
1. Install Python.
2. Create virtual environment:
   python -m venv .venv

3. Install dependencies:
   .\.venv\Scripts\python.exe -m pip install -r requirements.txt

4. If helpdesk.db is missing, initialize database:
   .\.venv\Scripts\python.exe init_db.py

5. Run application:
   .\.venv\Scripts\python.exe app.py

6. Open browser:
   http://127.0.0.1:5055

TESTING
   .\.venv\Scripts\python.exe verify.py

NOTE
This is a local portfolio demonstration using fictional data.
Authentication, user roles and production deployment require
additional development.
