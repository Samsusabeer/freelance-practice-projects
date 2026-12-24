from pathlib import Path
from datetime import datetime
import sys
import math

from openpyxl import load_workbook

ROOT = Path(__file__).resolve().parent.parent

sys.path.insert(0, str(ROOT / "src"))

from sales_engine import SalesEngine
from report_exporter import ExcelReportExporter

engine = SalesEngine()

engine.load_excel(
    ROOT / "sample_data" / "Sample_Sales_2026.xlsx"
)

stamp = datetime.now().strftime("%Y%m%d_%H%M%S_%f")

output = ROOT / "reports" / f"Smart_Sales_Report_{stamp}.xlsx"

exporter = ExcelReportExporter(engine)
exporter.export(output)

assert output.exists()
assert output.stat().st_size > 0

wb = load_workbook(output)

expected = [
    "Executive Summary",
    "Sales Details",
    "Monthly Report",
    "Branch Report",
    "Category Report",
    "Product Report",
    "Payment Report"
]

assert wb.sheetnames == expected

print("\n=== WORKBOOK VERIFICATION ===")

for sheet in expected:
    print(f"SHEET PASS: {sheet}")

assert wb["Sales Details"].max_row == 504
print("TRANSACTION ROWS: PASS (500)")

assert wb["Monthly Report"].max_row == 16
print("MONTHLY ROWS: PASS (12)")

summary = {
    row[0]: row[1]
    for row in wb["Executive Summary"].iter_rows(
        min_row=5, max_col=2, values_only=True
    )
}

assert math.isclose(
    summary["Total Revenue"], 300009.0,
    abs_tol=0.01
)

assert math.isclose(
    summary["Gross Profit"], 95990.0,
    abs_tol=0.01
)

print("REVENUE AND PROFIT: PASS")

assert len(wb["Monthly Report"]._charts) == 1
print("EXCEL CHART: PASS")

assert all(len(wb[sheet].tables) == 1 for sheet in expected)
print("FORMATTED TABLES: PASS (7)")

wb.close()

print("FILE SIZE:", output.stat().st_size, "bytes")
print("REPORT FILE:", output)
print("ALL EXPORT TESTS: PASS")
