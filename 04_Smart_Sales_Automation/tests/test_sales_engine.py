from pathlib import Path
import sys
import math

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "src"))

from sales_engine import SalesEngine

engine = SalesEngine()

df = engine.load_excel(
    ROOT / "sample_data" / "Sample_Sales_2026.xlsx"
)

summary = engine.summary()

assert len(df) == 500
assert summary["Transactions"] == 500

assert math.isclose(
    summary["Total_Revenue"] - summary["Total_Cost"],
    summary["Gross_Profit"],
    abs_tol=0.01
)

print("\n=== SALES SUMMARY ===")

for key, value in summary.items():
    print(f"{key}: {value}")

reports = {
    "Monthly": engine.monthly_report(),
    "Branch": engine.branch_report(),
    "Category": engine.category_report(),
    "Product": engine.product_report(),
    "Payment": engine.payment_report()
}

print("\n=== REPORT VERIFICATION ===")

for name, report in reports.items():

    assert math.isclose(
        report["Revenue"].sum(),
        summary["Total_Revenue"],
        abs_tol=0.01
    )

    assert math.isclose(
        report["Gross_Profit"].sum(),
        summary["Gross_Profit"],
        abs_tol=0.01
    )

    assert report["Transactions"].sum() == 500

    print(f"{name}: PASS ({len(report)} groups)")

print("\n=== MONTHLY SALES REPORT ===")
print(reports["Monthly"].to_string(index=False))

print("\nALL SALES ENGINE TESTS: PASS")
