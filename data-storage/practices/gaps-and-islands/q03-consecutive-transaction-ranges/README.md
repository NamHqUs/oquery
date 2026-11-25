# Q03 - Group consecutive transaction IDs into ranges

**Section:** Gaps and Islands · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Collapse consecutive transaction IDs into ranges. Return each range's start, end, and number of IDs.

## Rules and assumptions

- Duplicate IDs are ignored.
- IDs are consecutive when they differ by exactly 1.

## Concept

For consecutive integers, `value - ROW_NUMBER()` is constant within a run. Grouping by that value gives one group per range.

## Example

| RangeStart | RangeEnd | IdCount |
|-----------:|---------:|--------:|
| 100        | 102      | 3       |
| 105        | 106      | 2       |
| 110        | 113      | 4       |

## Reference solution

```sql
USE Practice;
WITH Distinct_Ids AS (
    SELECT DISTINCT TransactionId FROM dbo.Transactions
),
Islands AS (
    SELECT TransactionId,
           TransactionId - ROW_NUMBER() OVER (ORDER BY TransactionId) AS IslandKey
    FROM Distinct_Ids
)
SELECT MIN(TransactionId) AS RangeStart,
       MAX(TransactionId) AS RangeEnd,
       COUNT(*)           AS IdCount
FROM Islands
GROUP BY IslandKey
ORDER BY RangeStart;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Transactions`, then compare with the example above.
