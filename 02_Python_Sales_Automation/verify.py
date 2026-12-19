from openpyxl import load_workbook

wb = load_workbook("Professional_Sales_Report.xlsx")
ws = wb["Dashboard"]

tests = {
    "Dashboard count": ws["B3"].value == 4,
    "Rejected count": ws["B4"].value == 3,
    "Total sales": ws["B5"].value == 445.50,
    "Clean sales": wb["Clean Sales"].max_row == 5,
    "Rejected rows": wb["Rejected Records"].max_row == 4,
    "Worksheets": len(wb.sheetnames) == 3,
    "Chart exists": len(ws._charts) == 1
}

for name, passed in tests.items():
    print(f"{name}: {'PASS' if passed else 'FAIL'}")

print(f"TOTAL: {sum(tests.values())}/{len(tests)} PASS")
