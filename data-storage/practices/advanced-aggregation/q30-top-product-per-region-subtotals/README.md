# Q30 - Top-selling product per region with category subtotals

**Section:** Advanced Aggregation · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For each region and category, return each product's sales amount, the category subtotal for that region, and a flag for the region's top-selling product.

## Rules and assumptions

- "Top-selling" means highest total `Amount` in the region. Ties go to the lower `ProductId`.
- The rank is region-wide, so the top product can sit in any category.

## Concept

1. Aggregate to one row per region and product, keeping the category.
2. Use `ROW_NUMBER` per region to find the top product.
3. Use `SUM ... OVER (PARTITION BY region, category)` for the category subtotal. This keeps the detail rows and adds the subtotal to each row, without a separate join.

## Example

| RegionId | CategoryId | ProductId | ProductAmount | CategorySubtotal | ProductRank | IsRegionTopProduct |
|---------:|-----------:|----------:|--------------:|-----------------:|------------:|-------------------:|
| 1        | 1          | 1         | 1000.00       | 1150.00          | 1           | 1                  |
| 1        | 1          | 2         | 150.00        | 1150.00          | 4           | 0                  |
| 1        | 2          | 3         | 300.00        | 600.00           | 2           | 0                  |
| 1        | 2          | 4         | 300.00        | 600.00           | 3           | 0                  |
| 2        | 1          | 2         | 500.00        | 500.00           | 1           | 1                  |
| 2        | 2          | 3         | 100.00        | 150.00           | 2           | 0                  |
| 2        | 2          | 4         | 50.00         | 150.00           | 3           | 0                  |

Region 1 ties on 300.00 (products 3 and 4): product 3 ranks higher because of the lower ProductId.

## Reference solution

```sql
USE Practice;
WITH RegionProduct AS (
    SELECT s.RegionId, s.ProductId, p.CategoryId, SUM(s.Amount) AS ProductAmount
    FROM dbo.Sales s
    JOIN dbo.Products p ON p.ProductId = s.ProductId
    GROUP BY s.RegionId, s.ProductId, p.CategoryId
),
Ranked AS (
    SELECT RegionId, ProductId, CategoryId, ProductAmount,
           ROW_NUMBER() OVER (PARTITION BY RegionId ORDER BY ProductAmount DESC, ProductId) AS ProductRank,
           SUM(ProductAmount) OVER (PARTITION BY RegionId, CategoryId)                     AS CategorySubtotal
    FROM RegionProduct
)
SELECT RegionId,
       CategoryId,
       ProductId,
       ProductAmount,
       CategorySubtotal,
       ProductRank,
       CAST(CASE WHEN ProductRank = 1 THEN 1 ELSE 0 END AS bit) AS IsRegionTopProduct
FROM Ranked
ORDER BY RegionId, CategoryId, ProductRank;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Sales` and `dbo.Products`, then compare with the example above.
