# Q25 - Customers who purchased every product a specific customer purchased

**Section:** Relational Division · **Difficulty:** Expert · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For a reference customer (`@RefCustomer = 1`), return every other customer who bought all of the products that the reference customer bought. Extra products are allowed.

## Rules and assumptions

- The reference customer is excluded from the result.
- Duplicate purchases count once.

## Concept

Division where the divisor is a set taken from another customer. Build the reference customer's distinct product set, count how many of those products each other customer bought, and keep customers whose count equals the size of the reference set.

## Example

| CustomerId |
|-----------:|
| 2          |
| 4          |

Customer 2 bought products 1, 2, 3, and 4 (a superset). Customer 4 bought exactly 1, 2, 3, with a duplicate. Customer 3 is missing product 3. Customer 5 shares no products.

## Reference solution

```sql
USE Practice;
DECLARE @RefCustomer int = 1;

WITH RefProducts AS (
    SELECT DISTINCT ProductId FROM dbo.Purchases WHERE CustomerId = @RefCustomer
),
MatchCounts AS (
    SELECT p.CustomerId, COUNT(DISTINCT p.ProductId) AS MatchedProducts
    FROM dbo.Purchases p
    JOIN RefProducts r ON r.ProductId = p.ProductId
    GROUP BY p.CustomerId
)
SELECT m.CustomerId
FROM MatchCounts m
WHERE m.CustomerId <> @RefCustomer
  AND m.MatchedProducts = (SELECT COUNT(*) FROM RefProducts)
ORDER BY m.CustomerId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Purchases`, then compare with the example above.
