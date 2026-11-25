# Q09 - First and last transaction per customer

**Section:** Window Functions · **Difficulty:** Hard · **Schema:** `dbo` · **Setup:** [setup.sql](./setup.sql)

## Problem

For each customer, return the first and last transaction, with date and ID.

## Rules and assumptions

- Ties on `TransactionDate` are broken by `TransactionId`: the lowest ID is "first" and the highest ID is "last".
- A customer with one transaction has the same row as first and last.

## Concept

Number rows twice with `ROW_NUMBER`: ascending for first, descending for last. Both orderings include `TransactionId` as the tie-breaker, so the result is deterministic. `FIRST_VALUE`/`LAST_VALUE` also work, but `LAST_VALUE` needs an explicit frame (`ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING`).

## Example

| CustomerId | FirstTransactionId | FirstDate  | LastTransactionId | LastDate   |
|-----------:|-------------------:|------------|------------------:|------------|
| 1          | 1                  | 2024-01-05 | 3                 | 2024-03-10 |
| 2          | 4                  | 2024-02-01 | 4                 | 2024-02-01 |
| 3          | 5                  | 2024-01-10 | 7                 | 2024-02-20 |

## Reference solution

```sql
USE Practice;
WITH Ranked AS (
    SELECT CustomerId, TransactionId, TransactionDate,
           ROW_NUMBER() OVER (PARTITION BY CustomerId ORDER BY TransactionDate, TransactionId)     AS FirstRn,
           ROW_NUMBER() OVER (PARTITION BY CustomerId ORDER BY TransactionDate DESC, TransactionId DESC) AS LastRn
    FROM dbo.Transactions
)
SELECT CustomerId,
       MAX(CASE WHEN FirstRn = 1 THEN TransactionId   END) AS FirstTransactionId,
       MAX(CASE WHEN FirstRn = 1 THEN TransactionDate END) AS FirstDate,
       MAX(CASE WHEN LastRn  = 1 THEN TransactionId   END) AS LastTransactionId,
       MAX(CASE WHEN LastRn  = 1 THEN TransactionDate END) AS LastDate
FROM Ranked
GROUP BY CustomerId
ORDER BY CustomerId;
```

## How to run

1. Run `setup.sql`.
2. Write your query against `dbo.Transactions`, then compare with the example above.
