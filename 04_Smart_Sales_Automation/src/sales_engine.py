from pathlib import Path
import pandas as pd
import numpy as np


class SalesEngine:

    REQUIRED_COLUMNS = [
        "Invoice_ID",
        "Date",
        "Branch",
        "Category",
        "Product",
        "Quantity",
        "Unit_Price",
        "Unit_Cost",
        "Payment_Method",
        "Currency"
    ]

    def __init__(self):
        self.data = None

    def load_excel(self, file_path):

        self.data = None
        path = Path(file_path)

        if not path.is_file():
            raise FileNotFoundError(path)

        df = pd.read_excel(path, engine="openpyxl")

        df.columns = df.columns.astype(str).str.strip()

        if df.columns.duplicated().any():
            raise ValueError("Duplicate column names detected.")

        missing = [
            col for col in self.REQUIRED_COLUMNS
            if col not in df.columns
        ]

        if missing:
            raise ValueError(f"Missing columns: {missing}")

        if df.empty:
            raise ValueError("Excel file contains no records.")

        df = df[self.REQUIRED_COLUMNS].copy()

        if df.isna().any().any():
            raise ValueError("Missing values detected.")

        text_columns = [
            "Invoice_ID", "Branch", "Category",
            "Product", "Payment_Method", "Currency"
        ]

        for col in text_columns:
            df[col] = df[col].astype(str).str.strip()

            if df[col].eq("").any():
                raise ValueError(f"Empty values in {col}")

        if df["Invoice_ID"].duplicated().any():
            raise ValueError("Duplicate invoice IDs detected.")

        df["Date"] = pd.to_datetime(
            df["Date"],
            format="ISO8601",
            errors="coerce"
        )

        if df["Date"].isna().any():
            raise ValueError("Invalid sales dates detected.")

        for col in ["Quantity", "Unit_Price", "Unit_Cost"]:
            df[col] = pd.to_numeric(
                df[col], errors="coerce"
            )

            if not np.isfinite(df[col]).all():
                raise ValueError(f"Invalid values in {col}")

        if (df["Quantity"] <= 0).any():
            raise ValueError("Quantity must be positive.")

        if (df["Quantity"] % 1 != 0).any():
            raise ValueError("Quantity must be a whole number.")

        if (df[["Unit_Price", "Unit_Cost"]] < 0).any().any():
            raise ValueError("Negative prices or costs detected.")

        df["Currency"] = df["Currency"].str.upper()

        if not df["Currency"].eq("USD").all():
            raise ValueError("This version supports USD only.")

        # Conservative limits for this release.
        limits = {
            "Quantity": 1_000_000,
            "Unit_Price": 1_000_000,
            "Unit_Cost": 1_000_000
        }

        if len(df) > 100_000:
            raise ValueError("Maximum 100,000 records supported.")

        for col, limit in limits.items():
            if (df[col] > limit).any():
                raise ValueError(
                    f"Numeric limit exceeded in {col}."
                )

        df["Quantity"] = df["Quantity"].astype("int64")
        df["Unit_Price"] = df["Unit_Price"].astype("float64")
        df["Unit_Cost"] = df["Unit_Cost"].astype("float64")

        df["Revenue"] = (
            df["Quantity"] * df["Unit_Price"]
        ).round(2)

        df["Total_Cost"] = (
            df["Quantity"] * df["Unit_Cost"]
        ).round(2)

        df["Gross_Profit"] = (
            df["Revenue"] - df["Total_Cost"]
        ).round(2)

        if not np.isfinite(
            df[["Revenue", "Total_Cost", "Gross_Profit"]]
        ).all().all():
            raise ValueError("Calculation overflow detected.")

        totals = df[["Revenue", "Total_Cost"]].sum()

        if not np.isfinite(totals).all():
            raise ValueError("Aggregate calculation overflow.")

        if (totals > 1_000_000_000_000).any():
            raise ValueError("Aggregate financial limit exceeded.")

        df["Month"] = df["Date"].dt.strftime("%Y-%m")

        self.data = df

        return df.copy()

    def require_data(self):
        if self.data is None:
            raise RuntimeError("Load a sales file first.")

    def summary(self):

        self.require_data()

        df = self.data

        revenue = float(df["Revenue"].sum())
        cost = float(df["Total_Cost"].sum())
        profit = float(df["Gross_Profit"].sum())
        transactions = int(df["Invoice_ID"].nunique())

        return {
            "Transactions": transactions,
            "Units_Sold": int(df["Quantity"].sum()),
            "Total_Revenue": round(revenue, 2),
            "Total_Cost": round(cost, 2),
            "Gross_Profit": round(profit, 2),
            "Profit_Margin": round(
                profit / revenue * 100, 2
            ) if revenue else None,
            "Average_Order_Value": round(
                revenue / transactions, 2
            ) if transactions else 0
        }

    def grouped_report(self, column):

        self.require_data()

        allowed = [
            "Month", "Branch", "Category",
            "Product", "Payment_Method"
        ]

        if column not in allowed:
            raise ValueError("Invalid report group.")

        report = self.data.groupby(
            column, as_index=False
        ).agg(
            Transactions=("Invoice_ID", "nunique"),
            Units_Sold=("Quantity", "sum"),
            Revenue=("Revenue", "sum"),
            Total_Cost=("Total_Cost", "sum"),
            Gross_Profit=("Gross_Profit", "sum")
        )

        denominator = report["Revenue"].replace(0, np.nan)

        report["Profit_Margin"] = (
            report["Gross_Profit"] / denominator * 100
        ).round(2)

        if column == "Month":
            return report.sort_values(column).reset_index(drop=True)

        return report.sort_values(
            "Revenue", ascending=False
        ).reset_index(drop=True)

    def monthly_report(self):
        return self.grouped_report("Month")

    def branch_report(self):
        return self.grouped_report("Branch")

    def category_report(self):
        return self.grouped_report("Category")

    def product_report(self):
        return self.grouped_report("Product")

    def payment_report(self):
        return self.grouped_report("Payment_Method")
