from pathlib import Path
from tempfile import TemporaryDirectory
import sys
import unittest
import pandas as pd

ROOT = Path(__file__).resolve().parent.parent

sys.path.insert(0, str(ROOT / "src"))

from sales_engine import SalesEngine
from report_exporter import ExcelReportExporter


class SalesQualityTests(unittest.TestCase):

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

    def save_data(self, df):

        path = self.folder / "qa_input.xlsx"

        df.to_excel(
            path,
            index=False,
            engine="openpyxl"
        )

        return path

    def reject_data(self, df, message):

        path = self.save_data(df)

        with self.assertRaisesRegex(ValueError, message):
            self.engine.load_excel(path)

        self.assertIsNone(self.engine.data)

    def test_01_valid_data(self):

        df = self.engine.load_excel(self.sample)

        self.assertEqual(len(df), 500)

        result = self.engine.summary()

        self.assertAlmostEqual(
            result["Total_Revenue"], 300009.0
        )

        self.assertAlmostEqual(
            result["Gross_Profit"], 95990.0
        )

    def test_02_missing_column(self):

        df = self.data.drop(columns=["Quantity"])

        self.reject_data(df, "Missing columns")

    def test_03_missing_value(self):

        self.data.loc[0, "Product"] = None

        self.reject_data(self.data, "Missing values")

    def test_04_duplicate_invoice(self):

        self.data.loc[1, "Invoice_ID"] = (
            self.data.loc[0, "Invoice_ID"]
        )

        self.reject_data(self.data, "Duplicate invoice")

    def test_05_invalid_date(self):

        self.data["Date"] = self.data["Date"].astype(object)

        self.data.loc[0, "Date"] = "Invalid-Date"

        self.reject_data(self.data, "Invalid sales dates")

    def test_06_negative_quantity(self):

        self.data.loc[0, "Quantity"] = -5

        self.reject_data(self.data, "Quantity must be positive")

    def test_07_zero_quantity(self):

        self.data.loc[0, "Quantity"] = 0

        self.reject_data(self.data, "Quantity must be positive")

    def test_08_decimal_quantity(self):

        self.data["Quantity"] = self.data["Quantity"].astype(float)

        self.data.loc[0, "Quantity"] = 2.5

        self.reject_data(self.data, "whole number")

    def test_09_negative_price(self):

        self.data.loc[0, "Unit_Price"] = -100

        self.reject_data(self.data, "Negative prices or costs")

    def test_10_negative_cost(self):

        self.data.loc[0, "Unit_Cost"] = -50

        self.reject_data(self.data, "Negative prices or costs")

    def test_11_invalid_number(self):

        self.data["Unit_Price"] = (
            self.data["Unit_Price"].astype(object)
        )

        self.data.loc[0, "Unit_Price"] = "ABC"

        self.reject_data(self.data, "Invalid values")

    def test_12_unsupported_currency(self):

        self.data.loc[0, "Currency"] = "EUR"

        self.reject_data(self.data, "USD only")

    def test_13_blank_product(self):

        self.data.loc[0, "Product"] = "   "

        self.reject_data(self.data, "Empty values")

    def test_14_empty_workbook(self):

        df = self.data.iloc[0:0]

        self.reject_data(df, "no records")

    def test_15_corrupted_workbook(self):

        path = self.folder / "corrupted.xlsx"

        path.write_bytes(b"Invalid Excel workbook")

        from zipfile import BadZipFile

        with self.assertRaises(BadZipFile):
            self.engine.load_excel(path)

        self.assertIsNone(self.engine.data)

    def test_16_missing_file(self):

        with self.assertRaises(FileNotFoundError):

            self.engine.load_excel(
                self.folder / "missing.xlsx"
            )

    def test_17_zero_revenue(self):

        df = self.data.head(1).copy()

        df["Unit_Price"] = 0

        self.engine.load_excel(self.save_data(df))

        summary = self.engine.summary()

        self.assertEqual(summary["Total_Revenue"], 0)
        self.assertIsNone(summary["Profit_Margin"])

        self.assertTrue(
            pd.isna(
                self.engine.monthly_report()
                .iloc[0]["Profit_Margin"]
            )
        )

    def test_18_loss_making_sale(self):

        df = self.data.head(1).copy()

        df["Quantity"] = 2
        df["Unit_Price"] = 50
        df["Unit_Cost"] = 100

        self.engine.load_excel(self.save_data(df))

        summary = self.engine.summary()

        self.assertEqual(summary["Total_Revenue"], 100)
        self.assertEqual(summary["Total_Cost"], 200)
        self.assertEqual(summary["Gross_Profit"], -100)
        self.assertEqual(summary["Profit_Margin"], -100)

    def test_19_export_overwrite_protection(self):

        self.engine.load_excel(self.sample)

        path = self.folder / "protected.xlsx"

        original = b"Existing file must remain unchanged"

        path.write_bytes(original)

        exporter = ExcelReportExporter(self.engine)

        with self.assertRaises(FileExistsError):
            exporter.export(path)

        self.assertEqual(path.read_bytes(), original)

    def test_20_failed_import_clears_engine(self):

        self.engine.load_excel(self.sample)

        self.assertIsNotNone(self.engine.data)

        self.data.loc[0, "Quantity"] = -10

        self.reject_data(
            self.data,
            "Quantity must be positive"
        )

    def test_21_report_without_data(self):

        with self.assertRaises(RuntimeError):
            self.engine.summary()

        with self.assertRaises(RuntimeError):
            self.engine.monthly_report()

    def test_22_invalid_report_group(self):

        self.engine.load_excel(self.sample)

        with self.assertRaises(ValueError):

            self.engine.grouped_report("Invalid_Group")


if __name__ == "__main__":
    unittest.main(verbosity=2)
