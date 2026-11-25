# Q21 - Customers who purchased ALL products in a category

**Section:** Relational Division · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

Return the customers who bought every product in category 1 (`@CategoryId = 1`). Buying other categories does not matter.

## Rules and assumptions

- Duplicate purchases of the same product count once.
- A category with no products returns no customers.

## Concept

Relational division by counting. Count the **distinct** products in the category that each customer bought, and keep customers whose count equals the number of products in the category. The `DISTINCT` is what makes duplicate purchases safe.

## Example

| CustomerId |
|-----------:|
| 1          |
| 3          |

Customer 2 is missing Juice (product 3).

## Reference solution

```sql
USE Practice;
DECLARE @CategoryId int = 1;

SELECT p.CustomerId
FROM dbo.Purchases p
    JOIN dbo.Products pr ON pr.ProductId = p.ProductId
WHERE pr.CategoryId = @CategoryId
GROUP BY p.CustomerId
HAVING COUNT(DISTINCT p.ProductId) = (
    SELECT COUNT(*) FROM dbo.Products WHERE CategoryId = @CategoryId
)
ORDER BY p.CustomerId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Purchases` and `dbo.Products`, then compare with the example above.
