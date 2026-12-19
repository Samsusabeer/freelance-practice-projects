import csv
from decimal import Decimal, InvalidOperation
from collections import defaultdict

valid = []
rejected = []
seen = set()
duplicates = 0
invalid = 0
totals = defaultdict(Decimal)

with open("sales.csv", encoding="utf-8-sig", newline="") as file:
    reader = csv.DictReader(file)

    for row in reader:
        tid = row["TransactionID"].strip()
        region = row["Region"].strip()

        try:
            amount = Decimal(row["Amount"])

            if not amount.is_finite() or amount < 0:
                raise ValueError("Invalid amount")

            if not tid or not region:
                raise ValueError("Missing ID or region")

        except (InvalidOperation, ValueError):
            invalid += 1
            rejected.append({**row, "Reason": "Invalid data"})
            continue

        if tid in seen:
            duplicates += 1
            rejected.append({**row, "Reason": "Duplicate ID"})
            continue

        seen.add(tid)

        valid.append({
            "TransactionID": tid,
            "Region": region,
            "Amount": f"{amount:.2f}"
        })

        totals[region] += amount

with open("clean_sales.csv", "w", newline="", encoding="utf-8") as file:
    writer = csv.DictWriter(
        file, fieldnames=["TransactionID", "Region", "Amount"]
    )
    writer.writeheader()
    writer.writerows(valid)

with open("rejected_sales.csv", "w", newline="", encoding="utf-8") as file:
    writer = csv.DictWriter(
        file, fieldnames=["TransactionID", "Region", "Amount", "Reason"]
    )
    writer.writeheader()
    writer.writerows(rejected)

total = sum(totals.values(), Decimal("0"))

report = [
    "SALES AUTOMATION REPORT",
    "-----------------------",
    f"Valid records: {len(valid)}",
    f"Duplicate records: {duplicates}",
    f"Invalid records: {invalid}",
    f"Total sales: QAR {total:.2f}",
    "",
    "REGIONAL SUMMARY"
]

for region, amount in sorted(totals.items()):
    report.append(f"{region}: QAR {amount:.2f}")

result = "\n".join(report)

with open("summary.txt", "w", encoding="utf-8") as file:
    file.write(result)

print(result)
print("\nAutomation completed successfully!")
