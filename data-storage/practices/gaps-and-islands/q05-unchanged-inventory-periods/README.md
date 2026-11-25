# Q05 - Periods when inventory quantity remained unchanged

**Section:** Gaps and Islands · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For each product, return each period where the quantity stayed the same. Show the quantity, start date, end date, and number of snapshots in the period.

## Rules and assumptions

- A new period starts when the quantity differs from the previous snapshot.
- A NULL quantity is a value of its own. NULL to NULL counts as unchanged, and NULL to a number is a change.

## Concept

Use `LAG` to flag where a new period starts, then a running `SUM` of those flags to number the periods. The NULL-safe comparison is `(a = b) OR (a IS NULL AND b IS NULL)`.

## Example

| ProductId | Quantity | StartDate  | EndDate    | SnapshotCount |
|----------:|---------:|------------|------------|--------------:|
| 1         | 50       | 2024-01-01 | 2024-01-02 | 2             |
| 1         | 45       | 2024-01-03 | 2024-01-05 | 3             |
| 1         | NULL     | 2024-01-06 | 2024-01-07 | 2             |
| 1         | 50       | 2024-01-08 | 2024-01-08 | 1             |
| 2         | 10       | 2024-01-01 | 2024-01-03 | 3             |

## Reference solution

```sql
USE Practice;
WITH WithPrev AS (
    SELECT ProductId, SnapshotDate, Quantity,
           LAG(Quantity)     OVER (PARTITION BY ProductId ORDER BY SnapshotDate) AS PrevQuantity,
           LAG(SnapshotDate) OVER (PARTITION BY ProductId ORDER BY SnapshotDate) AS PrevDate
    FROM dbo.InventorySnapshots
),
Flagged AS (
    SELECT *,
           CASE WHEN PrevDate IS NOT NULL
                 AND (Quantity = PrevQuantity OR (Quantity IS NULL AND PrevQuantity IS NULL))
                THEN 0 ELSE 1 END AS IsNewPeriod
    FROM WithPrev
),
Periods AS (
    SELECT *, SUM(IsNewPeriod) OVER (PARTITION BY ProductId ORDER BY SnapshotDate ROWS UNBOUNDED PRECEDING) AS PeriodId
    FROM Flagged
)
SELECT ProductId, Quantity,
       MIN(SnapshotDate) AS StartDate,
       MAX(SnapshotDate) AS EndDate,
       COUNT(*)          AS SnapshotCount
FROM Periods
GROUP BY ProductId, PeriodId, Quantity
ORDER BY ProductId, StartDate;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.InventorySnapshots`, then compare with the example above.
