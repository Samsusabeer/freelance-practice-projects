from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch
import sys
import unittest

import pandas as pd

from openpyxl import load_workbook
from matplotlib.figure import Figure
from matplotlib.backends.backend_agg import FigureCanvasAgg

ROOT = Path(__file__).resolve().parent.parent

sys.path.insert(0, str(ROOT / "src"))

from sales_engine import SalesEngine
from report_exporter import ExcelReportExporter
from safe_export import safe_export_path


class SecurityTests(unittest.TestCase):

    def setUp(self):

        self.temp = TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)

        self.folder = Path(self.temp.name)

        self.sample = (
            ROOT / "sample_data" / "Sample_Sales_2026.xlsx"
        )

        self.data = pd.read_excel(
            self.sample,
            engine="openpyxl"
        )

        self.engine = SalesEngine()

    def load_data(self, df):

        path = self.folder / "input.xlsx"

        df.to_excel(
            path,
            index=False,
            engine="openpyxl"
        )

        return self.engine.load_excel(path)

    def assert_no_temporary_files(self):

        self.assertEqual(
            list(self.folder.glob(".smart_sales_*")),
            []
        )

    def test_01_formula_injection(self):

        self.engine.load_excel(self.sample)

        payload = "=1+1"

        self.engine.data.loc[0, "Product"] = payload
        self.engine.data.loc[0, "Branch"] = payload
        self.engine.data.loc[0, "Category"] = payload
        self.engine.data.loc[0, "Invoice_ID"] = payload
        self.engine.data.loc[0, "Payment_Method"] = payload

        output = self.folder / "formula_test.xlsx"

        ExcelReportExporter(self.engine).export(output)

        workbook = load_workbook(
            output, data_only=False
        )

        try:

            matches = 0

            for sheet in workbook.worksheets:

                for row in sheet.iter_rows():

                    for cell in row:

                        self.assertNotEqual(
                            cell.data_type, "f"
                        )

                        if cell.value == payload:

                            self.assertEqual(
                                cell.data_type, "s"
                            )

                            matches += 1

            self.assertGreaterEqual(matches, 9)

        finally:

            workbook.close()

    def test_02_literal_text_preserved(self):

        self.engine.load_excel(self.sample)

        values = [
            "+123",
            "-123",
            "@Example",
            "#REF!",
            "=SUM(1,2)"
        ]

        for index, value in enumerate(values):

            self.engine.data.loc[index, "Product"] = value

        output = self.folder / "literal_text.xlsx"

        ExcelReportExporter(self.engine).export(output)

        workbook = load_workbook(output)

        try:

            sheet = workbook["Sales Details"]

            for index, expected in enumerate(values):

                cell = sheet.cell(
                    row=index + 5,
                    column=5
                )

                self.assertEqual(cell.value, expected)
                self.assertEqual(cell.data_type, "s")

        finally:

            workbook.close()

    def test_03_extreme_quantity(self):

        df = self.data.head(1).copy()

        df["Quantity"] = 1_000_001

        with self.assertRaisesRegex(
            ValueError, "Numeric limit exceeded"
        ):
            self.load_data(df)

    def test_04_extreme_price(self):

        df = self.data.head(1).copy()

        df["Unit_Price"] = 1_000_001

        with self.assertRaisesRegex(
            ValueError, "Numeric limit exceeded"
        ):
            self.load_data(df)

    def test_05_extreme_cost(self):

        df = self.data.head(1).copy()

        df["Unit_Cost"] = 1_000_001

        with self.assertRaisesRegex(
            ValueError, "Numeric limit exceeded"
        ):
            self.load_data(df)

    def test_06_aggregate_limit(self):

        df = self.data.head(2).copy()

        df["Quantity"] = 1_000_000
        df["Unit_Price"] = 1_000_000

        with self.assertRaisesRegex(
            ValueError, "Aggregate financial limit"
        ):
            self.load_data(df)

    def test_07_valid_boundary(self):

        df = self.data.head(1).copy()

        df["Quantity"] = 1_000_000
        df["Unit_Price"] = 1_000_000
        df["Unit_Cost"] = 1_000_000

        self.load_data(df)

        summary = self.engine.summary()

        self.assertEqual(
            summary["Total_Revenue"],
            1_000_000_000_000
        )

        self.assertEqual(
            summary["Gross_Profit"], 0
        )

    def test_08_failed_export_cleanup(self):

        output = self.folder / "failed.xlsx"

        with self.assertRaises(RuntimeError):

            with safe_export_path(output) as temp:

                temp.write_bytes(b"Partial export")

                raise RuntimeError("Simulated failure")

        self.assertFalse(output.exists())
        self.assert_no_temporary_files()

    def test_09_empty_export_rejection(self):

        output = self.folder / "empty.xlsx"

        with self.assertRaises(OSError):

            with safe_export_path(output):

                pass

        self.assertFalse(output.exists())
        self.assert_no_temporary_files()

    def test_10_existing_file_protection(self):

        output = self.folder / "protected.xlsx"

        output.write_bytes(b"Original file")

        with self.assertRaises(FileExistsError):

            with safe_export_path(output):

                pass

        self.assertEqual(
            output.read_bytes(),
            b"Original file"
        )

    def test_11_destination_collision(self):

        output = self.folder / "collision.xlsx"

        with self.assertRaises(FileExistsError):

            with safe_export_path(output) as temp:

                temp.write_bytes(b"New export")

                output.write_bytes(
                    b"Existing customer file"
                )

        self.assertEqual(
            output.read_bytes(),
            b"Existing customer file"
        )

        self.assert_no_temporary_files()

    def test_12_successful_export(self):

        output = self.folder / "success.xlsx"

        with safe_export_path(output) as temp:

            temp.write_bytes(b"Completed export")

        self.assertEqual(
            output.read_bytes(),
            b"Completed export"
        )

        self.assert_no_temporary_files()

    def test_13_excel_failure_cleanup(self):

        self.engine.load_excel(self.sample)

        output = self.folder / "excel_failure.xlsx"

        exporter = ExcelReportExporter(self.engine)

        with patch.object(
            exporter,
            "add_monthly_chart",
            side_effect=RuntimeError(
                "Simulated chart creation failure"
            )
        ):

            with self.assertRaises(RuntimeError):

                exporter.export(output)

        self.assertFalse(output.exists())
        self.assert_no_temporary_files()

    def test_14_safe_png_generation(self):

        output = self.folder / "analytics.png"

        figure = Figure(figsize=(5, 3))

        FigureCanvasAgg(figure)

        ax = figure.add_subplot(111)

        ax.bar(["Jan", "Feb"], [100, 200])

        with safe_export_path(output) as temp:

            figure.savefig(
                temp,
                format="png",
                dpi=150
            )

        self.assertTrue(
            output.read_bytes().startswith(
                b"\x89PNG\r\n\x1a\n"
            )
        )

        self.assertGreater(
            output.stat().st_size, 1000
        )

        self.assert_no_temporary_files()

    def test_15_png_failure_cleanup(self):

        output = self.folder / "failed.png"

        with self.assertRaises(RuntimeError):

            with safe_export_path(output) as temp:

                temp.write_bytes(b"Partial PNG")

                raise RuntimeError(
                    "Simulated image export failure"
                )

        self.assertFalse(output.exists())
        self.assert_no_temporary_files()


if __name__ == "__main__":

    unittest.main(verbosity=2)
