# Q07 - 3-month moving average of sales

**Section:** Window Functions · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For each region and month, return the sales amount and the average of that month and the two months before it.

## Rules and assumptions

- Each region has one row per month with no gaps. Months are counted by row, not by calendar distance.
- For the first two months, the average uses fewer months. `MonthsInWindow` shows how many months were used.

## Concept

`AVG(...) OVER (PARTITION BY Region ORDER BY SalesMonth ROWS BETWEEN 2 PRECEDING AND CURRENT ROW)`. Use `ROWS`, not `RANGE`, because `RANGE` treats equal ordering values as one peer group.

## Example

| Region | SalesMonth | Amount | MovingAvg3M | MonthsInWindow |
|--------|------------|-------:|------------:|---------------:|
| East   | 2024-03-01 | 300.00 | 200.00      | 3              |
| East   | 2024-04-01 | 150.00 | 216.67      | 3              |
| East   | 2024-05-01 | 250.00 | 233.33      | 3              |
| West   | 2024-03-01 |  90.00 | 96.67       | 3              |
| West   | 2024-05-01 | 130.00 | 110.00      | 3              |

## Reference solution

```sql
USE Practice;
SELECT Region, SalesMonth, Amount,
       CAST(AVG(Amount) OVER (PARTITION BY Region ORDER BY SalesMonth
                              ROWS BETWEEN 2 PRECEDING AND CURRENT ROW) AS decimal(12, 2)) AS MovingAvg3M,
       COUNT(*) OVER (PARTITION BY Region ORDER BY SalesMonth
                      ROWS BETWEEN 2 PRECEDING AND CURRENT ROW) AS MonthsInWindow
FROM dbo.MonthlySales
ORDER BY Region, SalesMonth;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.MonthlySales`, then compare with the example above.
