# Q18 - Same product purchased more than once within 30 days

**Section:** Complex Joins · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Find customers who bought the same product in two different orders within 30 days of each other.

## Rules and assumptions

- **Pairwise interpretation:** any two orders of the same product by the same customer whose dates are at most 30 days apart. This is the interpretation used here.
- The alternative ("3+ purchases inside one 30-day window") is a sliding-window problem. Pick one and state it in your answer.
- Orders on the same day count as 0 days apart.

## Concept

Self-join orders on `CustomerId` and `ProductId`, use `OrderId > ` to get each pair once, and test `ABS(DATEDIFF(DAY, ...)) <= 30`.

## Example

| CustomerId | ProductId | FirstOrderId | SecondOrderId | FirstOrderDate | SecondOrderDate | DaysApart |
|-----------:|----------:|-------------:|--------------:|----------------|-----------------|----------:|
| 1          | 1         | 1            | 2             | 2024-01-01     | 2024-01-20      | 19        |
| 3          | 1         | 7            | 8             | 2024-01-01     | 2024-01-01      | 0         |

Customer 1 with orders 2 and 3 is 41 days apart. Customer 2 is 45 days apart.

## Reference solution

```sql
USE Practice;
SELECT a.CustomerId,
       a.ProductId,
       a.OrderId   AS FirstOrderId,
       b.OrderId   AS SecondOrderId,
       a.OrderDate AS FirstOrderDate,
       b.OrderDate AS SecondOrderDate,
       ABS(DATEDIFF(DAY, a.OrderDate, b.OrderDate)) AS DaysApart
FROM dbo.Orders a
JOIN dbo.Orders b
  ON b.CustomerId = a.CustomerId
 AND b.ProductId  = a.ProductId
 AND b.OrderId    > a.OrderId
WHERE ABS(DATEDIFF(DAY, a.OrderDate, b.OrderDate)) <= 30
ORDER BY a.CustomerId, a.ProductId, a.OrderDate;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Orders`, then compare with the example above.
