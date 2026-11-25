# Q28 - Multiple conditional aggregates in one query

**Section:** Advanced Aggregation · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For each customer, return several metrics in one pass: total orders, completed orders, completed revenue, cancelled orders, large completed orders (amount ≥ 500), average completed order value, and the number of orders with no amount.

## Rules and assumptions

- `Amount` can be NULL. `AVG` ignores NULLs, and `COUNT(*)` still counts the row.
- A customer with no completed orders gets `AvgCompletedOrderValue` = NULL, not 0.

## Concept

Use `CASE` inside each aggregate so every metric is a conditional aggregate over the same grouped rows. `SUM(CASE ... THEN 1 ELSE 0 END)` counts matches. `AVG(CASE ... THEN Amount END)` skips non-matching rows because the implicit ELSE is NULL. T-SQL has no `FILTER` clause, so use `CASE`.

## Example

| CustomerId | TotalOrders | CompletedOrders | CompletedRevenue | CancelledOrders | LargeCompletedOrders | AvgCompletedOrderValue | MissingAmountOrders |
|-----------:|------------:|----------------:|-----------------:|----------------:|---------------------:|-----------------------:|--------------------:|
| 1          | 4           | 2               | 800.00           | 1               | 1                    | 400.00                 | 1                   |
| 2          | 2           | 1               | 450.00           | 1               | 0                    | 450.00                 | 0                   |
| 3          | 1           | 0               | 0.00             | 0               | 0                    | NULL                   | 0                   |

## Reference solution

```sql
USE Practice;
SELECT CustomerId,
       COUNT(*)                                                         AS TotalOrders,
       SUM(CASE WHEN OrderStatus = 'Completed' THEN 1 ELSE 0 END)       AS CompletedOrders,
       SUM(CASE WHEN OrderStatus = 'Completed' THEN Amount ELSE 0 END)  AS CompletedRevenue,
       SUM(CASE WHEN OrderStatus = 'Cancelled' THEN 1 ELSE 0 END)       AS CancelledOrders,
       SUM(CASE WHEN OrderStatus = 'Completed' AND Amount >= 500 THEN 1 ELSE 0 END) AS LargeCompletedOrders,
       AVG(CASE WHEN OrderStatus = 'Completed' THEN Amount END)         AS AvgCompletedOrderValue,
       SUM(CASE WHEN Amount IS NULL THEN 1 ELSE 0 END)                  AS MissingAmountOrders
FROM dbo.Orders
GROUP BY CustomerId
ORDER BY CustomerId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Orders`, then compare with the example above.
