from pathlib import Path
from datetime import datetime, timedelta
import random
import pandas as pd

from openpyxl.styles import Font, PatternFill, Alignment
from openpyxl.worksheet.table import Table, TableStyleInfo
from openpyxl.utils import get_column_letter

ROOT = Path(__file__).resolve().parent.parent
OUTPUT = ROOT / "sample_data" / "Sample_Sales_2026.xlsx"

random.seed(2026)

products = [
    ("Electronics", "Laptop", 650, 850),
    ("Electronics", "Monitor", 130, 180),
    ("Electronics", "Printer", 100, 150),
    ("Accessories", "Mouse", 10, 20),
    ("Accessories", "Keyboard", 25, 45),
    ("Accessories", "USB Drive", 5, 12),
    ("Office Supplies", "Notebook", 2, 5),
    ("Office Supplies", "Pen Set", 3, 7),
    ("Office Supplies", "Paper Pack", 4, 8),
    ("Networking", "Router", 40, 65),
    ("Networking", "Network Switch", 30, 55),
    ("Networking", "Ethernet Cable", 3, 8),
    ("Furniture", "Office Chair", 70, 120),
    ("Furniture", "Office Desk", 100, 170),
    ("Furniture", "Storage Cabinet", 60, 100),
]

branches = ["Central", "North", "South", "West"]
payments = ["Cash", "Card", "Bank Transfer"]

records = []

for i in range(1, 501):
    category, product, cost, price = random.choice(products)

    date = datetime(2026, 1, 1) + timedelta(
        days=random.randint(0, 364)
    )

    records.append({
        "Invoice_ID": f"INV-{i:04d}",
        "Date": date,
        "Branch": random.choice(branches),
        "Category": category,
        "Product": product,
        "Quantity": random.randint(1, 10),
        "Unit_Price": price,
        "Unit_Cost": cost,
        "Payment_Method": random.choice(payments),
        "Currency": "USD"
    })

df = pd.DataFrame(records)
df = df.sort_values("Date").reset_index(drop=True)

assert len(df) == 500
assert df["Invoice_ID"].is_unique
assert not df.isna().any().any()

OUTPUT.parent.mkdir(parents=True, exist_ok=True)

if OUTPUT.exists():
    raise FileExistsError(f"Existing file protected: {OUTPUT}")

with pd.ExcelWriter(OUTPUT, engine="openpyxl") as writer:
    df.to_excel(writer, sheet_name="Sales_Data", index=False)

    ws = writer.sheets["Sales_Data"]
    ws.freeze_panes = "A2"

    for cell in ws[1]:
        cell.font = Font(bold=True, color="FFFFFF")
        cell.fill = PatternFill("solid", fgColor="17365D")
        cell.alignment = Alignment(horizontal="center")

    for column in ws.columns:
        letter = get_column_letter(column[0].column)
        width = max(len(str(cell.value or "")) for cell in column)
        ws.column_dimensions[letter].width = min(width + 4, 35)

    for row in range(2, ws.max_row + 1):
        ws.cell(row, 2).number_format = "yyyy-mm-dd"
        ws.cell(row, 7).number_format = '$#,##0.00'
        ws.cell(row, 8).number_format = '$#,##0.00'

    table = Table(
        displayName="SalesData",
        ref=f"A1:J{ws.max_row}"
    )

    table.tableStyleInfo = TableStyleInfo(
        name="TableStyleMedium2",
        showRowStripes=True
    )

    ws.add_table(table)

verified = pd.read_excel(OUTPUT, engine="openpyxl")

assert len(verified) == 500
assert verified["Invoice_ID"].is_unique
assert not verified.isna().any().any()

print("\n=== DATASET VERIFICATION ===")
print("Total records:", len(verified))
print("Unique invoices:", verified["Invoice_ID"].nunique())
print("Products:", verified["Product"].nunique())
print("Categories:", verified["Category"].nunique())
print("Branches:", verified["Branch"].nunique())
print("Missing values:", verified.isna().sum().sum())
print("Currency:", verified["Currency"].unique())
print("File size:", OUTPUT.stat().st_size, "bytes")
print("File:", OUTPUT)
print("DATASET GENERATION: PASS")
