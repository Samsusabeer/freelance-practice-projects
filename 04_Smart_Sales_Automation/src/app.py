import tkinter as tk
from tkinter import ttk, filedialog, messagebox
from pathlib import Path

from sales_engine import SalesEngine
from resource_paths import resource_file
from chart_engine import ChartEngine
from matplotlib.backends.backend_tkagg import FigureCanvasTkAgg
from report_exporter import ExcelReportExporter
from safe_export import safe_export_path
from datetime import datetime


class SmartSalesApp(tk.Tk):

    def __init__(self):
        super().__init__()

        self.title("Smart Sales Automation v1.0")
        self.iconbitmap(
            str(resource_file(
                "assets",
                "SmartSalesAutomation.ico"
            ))
        )

        self.geometry("1150x720")
        self.minsize(850, 550)
        self.configure(bg="#F1F5F9")

        self.engine = SalesEngine()
        self.current_file = None

        self.setup_styles()
        self.build_layout()
        self.show_dashboard()

    def setup_styles(self):

        style = ttk.Style(self)
        style.theme_use("clam")

        style.configure(
            "Treeview",
            background="#FFFFFF",
            foreground="#0F172A",
            fieldbackground="#FFFFFF",
            rowheight=30,
            font=("Segoe UI", 10)
        )

        style.configure(
            "Treeview.Heading",
            background="#17365D",
            foreground="#FFFFFF",
            font=("Segoe UI", 10, "bold"),
            padding=8
        )

        style.map(
            "Treeview",
            background=[("selected", "#2563EB")],
            foreground=[("selected", "#FFFFFF")]
        )

    def build_layout(self):

        header = tk.Frame(self, bg="#0F172A", height=80)
        header.pack(fill="x")
        header.pack_propagate(False)

        tk.Label(
            header,
            text="SMART SALES AUTOMATION",
            bg="#0F172A",
            fg="white",
            font=("Segoe UI", 19, "bold")
        ).pack(anchor="w", padx=22, pady=(12, 0))

        tk.Label(
            header,
            text="Business Intelligence & Reporting | Version 1.0",
            bg="#0F172A",
            fg="#94A3B8",
            font=("Segoe UI", 10)
        ).pack(anchor="w", padx=24)

        body = tk.Frame(self, bg="#F1F5F9")
        body.pack(fill="both", expand=True)

        sidebar = tk.Frame(body, bg="#1E293B", width=205)
        sidebar.pack(side="left", fill="y")
        sidebar.pack_propagate(False)

        tk.Label(
            sidebar,
            text="WORKSPACE",
            bg="#1E293B",
            fg="#94A3B8",
            font=("Segoe UI", 10, "bold")
        ).pack(anchor="w", padx=18, pady=(22, 10))

        buttons = [
            ("Dashboard", self.show_dashboard),
            ("Import Excel", self.import_excel),
            ("Load Sample Data", self.load_sample),
            ("Monthly Sales", lambda: self.show_report(
                "Monthly Sales", "Month")),
            ("Branch Report", lambda: self.show_report(
                "Branch Report", "Branch")),
            ("Category Report", lambda: self.show_report(
                "Category Report", "Category")),
            ("Product Report", lambda: self.show_report(
                "Product Report", "Product")),
            ("Payment Report", lambda: self.show_report(
                "Payment Report", "Payment_Method")),
            ("Business Analytics", self.show_analytics),
            ("Export Excel Report", self.export_excel_report),
            ("Exit Application", self.destroy)
        ]

        for name, command in buttons:
            tk.Button(
                sidebar,
                text=name,
                command=command,
                bg="#1E293B",
                fg="#FFFFFF",
                activebackground="#2563EB",
                activeforeground="#FFFFFF",
                relief="flat",
                anchor="w",
                padx=18,
                pady=10,
                cursor="hand2",
                font=("Segoe UI", 11)
            ).pack(fill="x", padx=5, pady=2)

        self.content = tk.Frame(body, bg="#F1F5F9")
        self.content.pack(
            side="left", fill="both",
            expand=True, padx=20, pady=18
        )

        self.status = tk.StringVar(value="Ready - Import a sales file")

        tk.Label(
            self,
            textvariable=self.status,
            bg="#E2E8F0",
            fg="#334155",
            anchor="w",
            padx=12,
            pady=6,
            font=("Segoe UI", 9)
        ).pack(fill="x", side="bottom")

    def clear_content(self):

        if getattr(self, "active_figure", None) is not None:
            self.active_figure.clear()
            self.active_figure = None

        self.chart_canvas = None
        for widget in self.content.winfo_children():
            widget.destroy()

    def page_title(self, text):

        tk.Label(
            self.content,
            text=text,
            bg="#F1F5F9",
            fg="#0F172A",
            font=("Segoe UI", 21, "bold")
        ).pack(anchor="w", pady=(0, 12))

    def import_excel(self):

        path = filedialog.askopenfilename(
            title="Select Sales Excel File",
            filetypes=[("Excel Workbook", "*.xlsx")]
        )

        if path:
            self.load_file(path)

    def load_sample(self):

        path = resource_file(
            "sample_data",
            "Sample_Sales_2026.xlsx"
        )

        self.load_file(path)

    def load_file(self, path):

        try:
            candidate = SalesEngine()
            candidate.load_excel(path)

            self.engine = candidate
            self.current_file = Path(path)

            self.status.set(
                f"Loaded: {self.current_file.name}"
                f" | {len(self.engine.data)} records"
            )

            self.show_dashboard()

        except Exception as exc:
            messagebox.showerror("Import Failed", str(exc))

    def show_dashboard(self):

        self.clear_content()
        self.page_title("Business Overview")

        if self.engine.data is None:

            tk.Label(
                self.content,
                text="Welcome to Smart Sales Automation",
                bg="#F1F5F9",
                fg="#334155",
                font=("Segoe UI", 15)
            ).pack(pady=35)

            ttk.Button(
                self.content,
                text="Load Sample Sales Data",
                command=self.load_sample
            ).pack(pady=10)

            ttk.Button(
                self.content,
                text="Import Excel File",
                command=self.import_excel
            ).pack(pady=10)

            return

        summary = self.engine.summary()

        margin = summary["Profit_Margin"]

        values = [
            ("TOTAL REVENUE",
             f'${summary["Total_Revenue"]:,.2f}'),
            ("TOTAL COST",
             f'${summary["Total_Cost"]:,.2f}'),
            ("GROSS PROFIT",
             f'${summary["Gross_Profit"]:,.2f}'),
            ("PROFIT MARGIN",
             f"{margin:.2f}%" if margin is not None else "N/A"),
            ("TRANSACTIONS",
             f'{summary["Transactions"]:,}'),
            ("UNITS SOLD",
             f'{summary["Units_Sold"]:,}')
        ]

        cards = tk.Frame(self.content, bg="#F1F5F9")
        cards.pack(fill="x")

        for col in range(3):
            cards.columnconfigure(col, weight=1)

        for index, (label, value) in enumerate(values):

            card = tk.Frame(
                cards,
                bg="white",
                highlightbackground="#CBD5E1",
                highlightthickness=1
            )

            card.grid(
                row=index // 3,
                column=index % 3,
                sticky="nsew",
                padx=4,
                pady=4
            )

            tk.Label(
                card,
                text=label,
                bg="white",
                fg="#64748B",
                font=("Segoe UI", 10, "bold")
            ).pack(anchor="w", padx=12, pady=(12, 4))

            tk.Label(
                card,
                text=value,
                bg="white",
                fg="#0F172A",
                font=("Segoe UI", 19, "bold")
            ).pack(anchor="w", padx=12, pady=(0, 12))

        tk.Label(
            self.content,
            text="Monthly Sales Overview",
            bg="#F1F5F9",
            fg="#0F172A",
            font=("Segoe UI", 14, "bold")
        ).pack(anchor="w", pady=(20, 8))

        self.create_table(self.engine.monthly_report())

    def show_report(self, title, column):

        if self.engine.data is None:
            messagebox.showwarning(
                "No Sales Data",
                "Import an Excel file or load sample data first."
            )
            return

        self.clear_content()
        self.page_title(title)

        self.create_table(
            self.engine.grouped_report(column)
        )



    def show_analytics(self):

        if self.engine.data is None:

            messagebox.showwarning(
                "No Sales Data",
                "Load sales data before opening analytics."
            )

            return

        self.clear_content()
        self.page_title("Business Analytics")

        toolbar = tk.Frame(
            self.content,
            bg="#F1F5F9"
        )

        toolbar.pack(fill="x", pady=(0, 12))

        self.chart_choice = tk.StringVar(
            value=ChartEngine.CHARTS[0]
        )

        selector = ttk.Combobox(
            toolbar,
            textvariable=self.chart_choice,
            values=ChartEngine.CHARTS,
            state="readonly",
            width=32
        )

        selector.pack(side="left", padx=(0, 8))

        selector.bind(
            "<<ComboboxSelected>>",
            lambda event: self.render_chart()
        )

        ttk.Button(
            toolbar,
            text="Export Chart PNG",
            command=self.export_chart_png
        ).pack(side="right")

        self.chart_frame = tk.Frame(
            self.content,
            bg="white"
        )

        self.chart_frame.pack(
            fill="both",
            expand=True
        )

        self.render_chart()

    def render_chart(self):

        try:

            if getattr(self, "active_figure", None) is not None:
                self.active_figure.clear()

            for widget in self.chart_frame.winfo_children():
                widget.destroy()

            self.active_figure = None
            self.chart_canvas = None

            charts = ChartEngine(self.engine)

            self.active_figure = charts.create_chart(
                self.chart_choice.get()
            )

            self.chart_canvas = FigureCanvasTkAgg(
                self.active_figure,
                master=self.chart_frame
            )

            self.chart_canvas.draw()

            self.chart_canvas.get_tk_widget().pack(
                fill="both",
                expand=True
            )

        except Exception as exc:

            self.active_figure = None

            messagebox.showerror(
                "Chart Error", str(exc)
            )

    def export_chart_png(self):

        if getattr(self, "active_figure", None) is None:

            messagebox.showwarning(
                "No Chart",
                "Generate a chart first."
            )

            return

        path = filedialog.asksaveasfilename(
            title="Export Chart Image",
            defaultextension=".png",
            initialfile=(
                self.chart_choice.get().replace(" ", "_")
                + ".png"
            ),
            filetypes=[("PNG Image", "*.png")]
        )

        if not path:
            return

        if Path(path).suffix.lower() != ".png":

            messagebox.showwarning(
                "Invalid File",
                "Please select a PNG filename."
            )

            return

        if Path(path).exists():

            messagebox.showwarning(
                "File Protected",
                "Please select a new filename."
            )

            return

        try:

            with safe_export_path(path) as temporary:

                self.active_figure.savefig(
                    temporary,
                    format="png",
                    dpi=300,
                    bbox_inches="tight",
                    facecolor="white"
                )

            messagebox.showinfo(
                "Export Successful",
                "High-resolution chart exported successfully."
            )

        except Exception as exc:

            messagebox.showerror(
                "Export Failed", str(exc)
            )

    def export_excel_report(self):

        if self.engine.data is None:

            messagebox.showwarning(
                "No Sales Data",
                "Import an Excel file or load sample data first."
            )

            return

        stamp = datetime.now().strftime("%Y%m%d_%H%M%S")

        default_name = f"Smart_Sales_Report_{stamp}.xlsx"

        path = filedialog.asksaveasfilename(
            title="Export Professional Sales Report",
            defaultextension=".xlsx",
            initialfile=default_name,
            filetypes=[
                ("Excel Workbook", "*.xlsx")
            ]
        )

        if not path:
            return

        output = Path(path)

        if output.exists():

            messagebox.showwarning(
                "File Already Exists",
                "Existing files are protected. "
                "Please select a new filename."
            )

            return

        try:

            self.status.set("Generating Excel report...")
            self.configure(cursor="watch")
            self.update_idletasks()

            exporter = ExcelReportExporter(self.engine)

            result = exporter.export(output)

            self.status.set(
                f"Report exported: {result.name}"
            )

            messagebox.showinfo(
                "Export Successful",
                "Professional Excel report generated successfully."
                + "\n\n"
                + str(result)
            )

        except Exception as exc:

            self.status.set("Excel report export failed.")

            messagebox.showerror(
                "Export Failed",
                str(exc)
            )

        finally:
            self.configure(cursor="")

    def create_table(self, df):

        frame = tk.Frame(self.content, bg="white")
        frame.pack(fill="both", expand=True)

        columns = list(df.columns)

        tree = ttk.Treeview(
            frame,
            columns=columns,
            show="headings"
        )

        vertical = ttk.Scrollbar(
            frame, orient="vertical", command=tree.yview
        )

        horizontal = ttk.Scrollbar(
            frame, orient="horizontal", command=tree.xview
        )

        tree.configure(
            yscrollcommand=vertical.set,
            xscrollcommand=horizontal.set
        )

        frame.rowconfigure(0, weight=1)
        frame.columnconfigure(0, weight=1)

        tree.grid(row=0, column=0, sticky="nsew")
        vertical.grid(row=0, column=1, sticky="ns")
        horizontal.grid(row=1, column=0, sticky="ew")

        for col in columns:

            tree.heading(col, text=col.replace("_", " "))

            tree.column(
                col,
                width=125,
                minwidth=100,
                anchor="center"
            )

        money_columns = [
            "Revenue", "Total_Cost", "Gross_Profit"
        ]

        for row in df.itertuples(index=False, name=None):

            formatted = []

            for col, value in zip(columns, row):

                if col in money_columns:
                    value = f"${value:,.2f}"

                elif col == "Profit_Margin":
                    value = (
                        "N/A" if value != value
                        else f"{value:.2f}%"
                    )

                formatted.append(value)

            tree.insert("", "end", values=formatted)


if __name__ == "__main__":
    app = SmartSalesApp()
    app.mainloop()
