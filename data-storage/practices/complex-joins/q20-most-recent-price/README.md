# Q20 - Match each transaction to the most recent applicable price

**Section:** Complex Joins · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For each sale, find the price that applied on the sale date: the latest price for that product whose effective date is on or before the sale date.

## Rules and assumptions

- Effective dates are inclusive: a price effective on the sale date applies.
- If two prices share the latest effective date, use the higher `PriceId`.
- A sale before any price for its product returns NULL.

## Concept

Use `OUTER APPLY` with `TOP (1)` ordered by `EffectiveDate DESC, PriceId DESC`. `OUTER APPLY` keeps sales with no applicable price. An index on `PriceHistory (ProductId, EffectiveDate)` makes this fast.

## Example

| SaleId | ProductId | SaleDate   | Quantity | ApplicablePrice | PriceEffectiveDate |
|-------:|----------:|------------|---------:|----------------:|--------------------|
| 1      | 1         | 2023-12-15 | 1        | NULL            | NULL               |
| 2      | 1         | 2024-02-10 | 2        | 10.00           | 2024-01-01         |
| 3      | 1         | 2024-03-01 | 1        | 13.00           | 2024-03-01         |
| 4      | 1         | 2024-05-05 | 4        | 13.00           | 2024-03-01         |
| 5      | 2         | 2024-01-15 | 3        | NULL            | NULL               |
| 6      | 2         | 2024-02-01 | 1        | 20.00           | 2024-02-01         |

## Reference solution

```sql
USE Practice;
SELECT s.SaleId,
       s.ProductId,
       s.SaleDate,
       s.Quantity,
       p.Price         AS ApplicablePrice,
       p.EffectiveDate AS PriceEffectiveDate,
       p.PriceId
FROM dbo.Sales s
OUTER APPLY (
    SELECT TOP (1) ph.PriceId, ph.EffectiveDate, ph.Price
    FROM dbo.PriceHistory ph
    WHERE ph.ProductId = s.ProductId
      AND ph.EffectiveDate <= s.SaleDate
    ORDER BY ph.EffectiveDate DESC, ph.PriceId DESC
) p
ORDER BY s.SaleId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Sales` and `dbo.PriceHistory`, then compare with the example above.
