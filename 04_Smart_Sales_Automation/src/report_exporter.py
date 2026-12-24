from pathlib import Path
import pandas as pd
from safe_export import safe_export_path

from openpyxl.styles import (
    Font, PatternFill, Alignment
)

from openpyxl.worksheet.table import (
    Table, TableStyleInfo
)

from openpyxl.chart import BarChart, Reference
from openpyxl.utils import get_column_letter


class ExcelReportExporter:

    def __init__(self, engine):
        self.engine = engine

    def export(self, output_path):

        self.engine.require_data()

        output = Path(output_path)

        if output.suffix.lower() != ".xlsx":
            raise ValueError("Output must be an Excel .xlsx file.")

        if output.exists():
            raise FileExistsError(
                f"Existing file protected: {output}"
            )

        output.parent.mkdir(parents=True, exist_ok=True)

        summary = self.engine.summary()

        summary_df = pd.DataFrame({
            "Performance Indicator": list(summary.keys()),
            "Value": list(summary.values())
        })

        reports = {
            "Executive Summary": summary_df,
            "Sales Details": self.engine.data.copy(),
            "Monthly Report": self.engine.monthly_report(),
            "Branch Report": self.engine.branch_report(),
            "Category Report": self.engine.category_report(),
            "Product Report": self.engine.product_report(),
            "Payment Report": self.engine.payment_report()
        }

        with safe_export_path(output) as temporary:
            with pd.ExcelWriter(
                temporary, engine="openpyxl"
            ) as writer:

                for index, (name, df) in enumerate(
                    reports.items(), start=1
                ):

                    df.to_excel(
                        writer,
                        sheet_name=name,
                        index=False,
                        startrow=3
                    )

                    ws = writer.sheets[name]

                    # All exported text must remain literal text.
                    for row in ws.iter_rows(min_row=5):
                        for cell in row:
                            if isinstance(cell.value, str):
                                cell.data_type = "s"

                    self.format_sheet(ws, df, name, index)

                    if name == "Executive Summary":
                        self.format_summary(ws)

                self.add_monthly_chart(
                    writer.sheets["Monthly Report"]
                )

        return output

    def format_sheet(self, ws, df, name, index):

        last_column = len(df.columns)
        last_row = len(df) + 4

        ws.sheet_view.showGridLines = False
        ws.sheet_properties.tabColor = "17365D"

        ws.merge_cells(
            start_row=1,
            start_column=1,
            end_row=1,
            end_column=last_column
        )

        ws["A1"] = "SMART SALES AUTOMATION"
        ws["A1"].font = Font(
            name="Calibri",
            size=18,
            bold=True,
            color="FFFFFF"
        )

        ws["A1"].fill = PatternFill(
            "solid", fgColor="17365D"
        )

        ws["A1"].alignment = Alignment(
            vertical="center"
        )

        ws.row_dimensions[1].height = 35

        ws.merge_cells(
            start_row=2,
            start_column=1,
            end_row=2,
            end_column=last_column
        )

        ws["A2"] = f"{name} | Currency: USD"
        ws["A2"].font = Font(
            size=12, bold=True, color="17365D"
        )

        ws.freeze_panes = "A5"

        money_columns = {
            "Unit_Price", "Unit_Cost", "Revenue",
            "Total_Cost", "Gross_Profit"
        }

        for col_index, column in enumerate(
            df.columns, start=1
        ):

            cell = ws.cell(4, col_index)

            cell.font = Font(
                bold=True, color="FFFFFF"
            )

            cell.fill = PatternFill(
                "solid", fgColor="17365D"
            )

            cell.alignment = Alignment(
                horizontal="center"
            )

            values = [
                len(str(ws.cell(row, col_index).value or ""))
                for row in range(4, last_row + 1)
            ]

            width = min(max(values) + 5, 38)

            ws.column_dimensions[
                get_column_letter(col_index)
            ].width = max(width, 15)

            for row in range(5, last_row + 1):

                cell = ws.cell(row, col_index)

                if column in money_columns:
                    cell.number_format = '$#,##0.00'

                elif column == "Profit_Margin":
                    cell.number_format = '0.00"%"'

                elif column == "Date":
                    cell.number_format = "yyyy-mm-dd"

                elif column in {
                    "Quantity", "Units_Sold", "Transactions"
                }:
                    cell.number_format = "#,##0"

        if len(df):

            table = Table(
                displayName=f"SalesReport{index}",
                ref=(
                    f"A4:{get_column_letter(last_column)}"
                    f"{last_row}"
                )
            )

            table.tableStyleInfo = TableStyleInfo(
                name="TableStyleMedium2",
                showRowStripes=True
            )

            ws.add_table(table)

    def format_summary(self, ws):

        ws.column_dimensions["A"].width = 35
        ws.column_dimensions["B"].width = 25

        currency_fields = {
            "Total_Revenue",
            "Total_Cost",
            "Gross_Profit",
            "Average_Order_Value"
        }

        for row in range(5, ws.max_row + 1):

            metric = ws.cell(row, 1).value
            value = ws.cell(row, 2)

            if metric in currency_fields:
                value.number_format = '$#,##0.00'

            elif metric == "Profit_Margin":
                value.number_format = '0.00"%"'

            else:
                value.number_format = "#,##0"

            ws.cell(row, 1).value = metric.replace("_", " ")

            if metric in {"Gross_Profit", "Profit_Margin"}:

                value.font = Font(
                    bold=True,
                    color="15803D" if value.value is not None
                    and value.value >= 0 else "B91C1C"
                )

    def add_monthly_chart(self, ws):

        chart = BarChart()
        chart.title = "Monthly Revenue and Gross Profit"
        chart.y_axis.title = "Amount (USD)"
        chart.x_axis.title = "Month"

        chart.width = 25
        chart.height = 12
        chart.style = 10

        revenue = Reference(
            ws, min_col=4,
            min_row=4, max_row=ws.max_row
        )

        profit = Reference(
            ws, min_col=6,
            min_row=4, max_row=ws.max_row
        )

        months = Reference(
            ws, min_col=1,
            min_row=5, max_row=ws.max_row
        )

        chart.add_data(
            revenue, titles_from_data=True
        )

        chart.add_data(
            profit, titles_from_data=True
        )

        chart.set_categories(months)

        ws.add_chart(chart, "I4")
