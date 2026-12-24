from matplotlib.figure import Figure
from matplotlib.ticker import FuncFormatter
import numpy as np


class ChartEngine:

    CHARTS = [
        "Monthly Revenue and Profit",
        "Monthly Profit Margin",
        "Branch Performance",
        "Category Revenue",
        "Top 10 Products"
    ]

    def __init__(self, engine):
        self.engine = engine

    def create_chart(self, chart_name):

        self.engine.require_data()

        if chart_name not in self.CHARTS:
            raise ValueError("Unknown chart type.")

        fig = Figure(
            figsize=(9, 4.8),
            dpi=100,
            facecolor="white",
            layout="constrained"
        )

        ax = fig.add_subplot(111)

        blue = "#2563EB"
        green = "#059669"

        currency = FuncFormatter(
            lambda value, pos: f"${value:,.0f}"
        )

        if chart_name == self.CHARTS[0]:

            df = self.engine.monthly_report()

            x = np.arange(len(df))

            ax.bar(
                x - 0.18, df["Revenue"],
                width=0.36, color=blue,
                label="Revenue"
            )

            ax.bar(
                x + 0.18, df["Gross_Profit"],
                width=0.36, color=green,
                label="Gross Profit"
            )

            ax.set_xticks(x)
            ax.set_xticklabels(
                df["Month"], rotation=45, ha="right"
            )

            ax.yaxis.set_major_formatter(currency)
            ax.legend(frameon=False)
            ax.set_ylabel("Amount (USD)")

        elif chart_name == self.CHARTS[1]:

            df = self.engine.monthly_report()

            ax.plot(
                df["Month"],
                df["Profit_Margin"],
                color=green,
                linewidth=2.5,
                marker="o"
            )

            ax.tick_params(axis="x", labelrotation=45)

            ax.yaxis.set_major_formatter(
                FuncFormatter(
                    lambda value, pos: f"{value:.0f}%"
                )
            )

            ax.set_ylabel("Gross Profit Margin")

        elif chart_name == self.CHARTS[2]:

            df = self.engine.branch_report()

            ax.bar(
                df["Branch"],
                df["Revenue"],
                color=blue
            )

            ax.yaxis.set_major_formatter(currency)
            ax.set_ylabel("Revenue (USD)")

        elif chart_name == self.CHARTS[3]:

            df = self.engine.category_report()

            ax.barh(
                df["Category"],
                df["Revenue"],
                color=blue
            )

            ax.invert_yaxis()
            ax.xaxis.set_major_formatter(currency)
            ax.set_xlabel("Revenue (USD)")

        elif chart_name == self.CHARTS[4]:

            df = self.engine.product_report().head(10)

            ax.barh(
                df["Product"],
                df["Revenue"],
                color=green
            )

            ax.invert_yaxis()
            ax.xaxis.set_major_formatter(currency)
            ax.set_xlabel("Revenue (USD)")

        ax.set_title(
            chart_name,
            fontsize=15,
            fontweight="bold",
            color="#0F172A",
            pad=15
        )

        ax.set_axisbelow(True)
        ax.grid(
            axis="x" if chart_name in self.CHARTS[3:] else "y",
            alpha=0.2
        )

        ax.spines["top"].set_visible(False)
        ax.spines["right"].set_visible(False)

        ax.tick_params(
            labelsize=9,
            colors="#334155"
        )

        return fig
