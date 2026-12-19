import csv
from collections import defaultdict
from decimal import Decimal
from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill, Alignment
from openpyxl.chart import BarChart, Reference

with open("clean_sales.csv", encoding="utf-8-sig") as file:
    clean = list(csv.DictReader(file))

with open("rejected_sales.csv", encoding="utf-8-sig") as file:
    rejected = list(csv.DictReader(file))

wb = Workbook()
summary = wb.active
summary.title = "Dashboard"

sales = wb.create_sheet("Clean Sales")
errors = wb.create_sheet("Rejected Records")

sales.append(["Transaction ID", "Region", "Amount (QAR)"])

totals = defaultdict(Decimal)

for row in clean:
    amount = Decimal(row["Amount"])
    sales.append([
        row["TransactionID"],
        row["Region"],
        float(amount)
    ])
    totals[row["Region"]] += amount

errors.append(["Transaction ID", "Region", "Amount", "Reason"])

for row in rejected:
    errors.append([
        row["TransactionID"],
        row["Region"],
        row["Amount"],
        row["Reason"]
    ])

summary.append(["SALES AUTOMATION DASHBOARD"])
summary.merge_cells("A1:C1")
summary.append([])
summary.append(["Total valid records", len(clean)])
summary.append(["Rejected records", len(rejected)])
summary.append(["Total sales (QAR)", float(sum(totals.values()))])
summary.append([])
summary.append(["Region", "Sales (QAR)"])

for region, amount in sorted(totals.items()):
    summary.append([region, float(amount)])

navy = "10243E"
blue = "1463DF"
white = "FFFFFF"
light = "EEF4FA"

def format_header(sheet, row):
    for cell in sheet[row]:
        cell.fill = PatternFill("solid", fgColor=navy)
        cell.font = Font(bold=True, color=white)
        cell.alignment = Alignment(vertical="center")
    sheet.row_dimensions[row].height = 26

for sheet in [sales, errors]:
    format_header(sheet, 1)
    sheet.freeze_panes = "A2"
    sheet.auto_filter.ref = sheet.dimensions

    for row in sheet.iter_rows(min_row=2):
        if row[0].row % 2 == 0:
            for cell in row:
                cell.fill = PatternFill("solid", fgColor=light)

    for col in ["A", "B", "C", "D"]:
        sheet.column_dimensions[col].width = 23

for cell in sales["C"][1:]:
    cell.number_format = "#,##0.00"

format_header(summary, 1)
format_header(summary, 7)

summary.column_dimensions["A"].width = 28
summary.column_dimensions["B"].width = 21
summary.column_dimensions["C"].width = 8

summary["B5"].number_format = "#,##0.00"
summary["B5"].font = Font(bold=True, size=16, color=blue)

for row in range(8, summary.max_row + 1):
    summary.cell(row, 2).number_format = "#,##0.00"

chart = BarChart()
chart.title = "Regional Sales"
chart.y_axis.title = "QAR"
chart.add_data(
    Reference(summary, min_col=2, min_row=7,
              max_row=summary.max_row),
    titles_from_data=True
)
chart.set_categories(
    Reference(summary, min_col=1, min_row=8,
              max_row=summary.max_row)
)
chart.width = 18
chart.height = 10

summary.add_chart(chart, "E3")

wb.save("Professional_Sales_Report.xlsx")

print("Excel report generated successfully!")
