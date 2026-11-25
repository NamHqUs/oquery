# Q19 - Products never purchased together

**Section:** Complex Joins · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Return every pair of products that never appear in the same order.

## Rules and assumptions

- Only products that were sold at least once are considered. A product with no order lines never appears in the result.
- A pair is unordered: `(1, 2)` and `(2, 1)` are the same pair, so return it once with `ProductA < ProductB`.
- Duplicate lines do not change the result.

## Concept

Build all product pairs (cross join with `ProductA < ProductB`), then keep the pairs where `NOT EXISTS` finds an order containing both. This is an anti-join on a self-join of the order lines.

## Example

Products 1, 2, and 3 are sold. Pairs: (1,2) appears in order 1, (1,3) appears in order 2, and (2,3) never appears together.

| ProductA | ProductB |
|---------:|---------:|
| 2        | 3        |

## Reference solution

```sql
USE Practice;
WITH SoldProducts AS (
    SELECT DISTINCT ProductId FROM dbo.OrderLines
),
ProductPairs AS (
    SELECT a.ProductId AS ProductA, b.ProductId AS ProductB
    FROM SoldProducts a
    JOIN SoldProducts b ON a.ProductId < b.ProductId
)
SELECT p.ProductA, p.ProductB
FROM ProductPairs p
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.OrderLines x
    JOIN dbo.OrderLines y
      ON y.OrderId = x.OrderId
    WHERE x.ProductId = p.ProductA
      AND y.ProductId = p.ProductB
)
ORDER BY p.ProductA, p.ProductB;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.OrderLines`, then compare with the example above.
