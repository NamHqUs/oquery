# Q02 - Missing invoice numbers in a sequence

**Section:** Gaps and Islands · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Return every invoice number that is missing between the lowest and highest invoice number.

## Rules and assumptions

- The range is `MIN(InvoiceNo)` to `MAX(InvoiceNo)` in the table.
- Duplicate invoice numbers do not create missing values.

## Concept

Generate the full range with a recursive CTE, then keep the numbers that have no matching row (anti-join with `NOT EXISTS`). Alternative: use a permanent numbers/tally table when the range is large.

## Example

Setup data covers 1 to 10 with duplicate 3.

| MissingInvoiceNo |
|-----------------:|
| 4                |
| 7                |
| 8                |

## Reference solution

```sql
USE Practice;
WITH Bounds AS (
    SELECT MIN(InvoiceNo) AS MinNo, MAX(InvoiceNo) AS MaxNo FROM dbo.Invoices
),
Sequence AS (
    SELECT MinNo AS n, MaxNo FROM Bounds
    UNION ALL
    SELECT n + 1, MaxNo FROM Sequence WHERE n < MaxNo
)
SELECT s.n AS MissingInvoiceNo
FROM Sequence s
WHERE NOT EXISTS (SELECT 1 FROM dbo.Invoices i WHERE i.InvoiceNo = s.n)
OPTION (MAXRECURSION 0);
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Invoices`, then compare with the example above.
