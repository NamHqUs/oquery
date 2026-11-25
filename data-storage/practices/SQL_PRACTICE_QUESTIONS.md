# Advanced SQL Server Practice - Hard Level

Six categories, 30 exercises. Designed around real-world business scenarios and Senior SQL Developer / Software Architect interview questions.

## Practice Rules

- SQL Server (T-SQL).
- Use CTEs, joins, window functions, and set-based operations where appropriate.
- Avoid cursors and loops.
- Consider duplicate records, NULL values, and edge cases.
- Work on one exercise at a time. Submit the SQL for review to identify bugs and evaluate correctness.

---

## 1. Gaps and Islands (Advanced, 5 exercises)

| # | Problem | Difficulty |
|---|---------|-----------|
| 1 | Find the longest consecutive activity days per employee. | Hard |
| 2 | Find missing invoice numbers in a sequence. | Hard |
| 3 | Group consecutive transaction IDs into ranges. | Hard |
| 4 | Find employees who worked at least 5 consecutive days. | Hard |
| 5 | Find periods when inventory quantity remained unchanged. | Expert |

**Notes:**
- #1 and #4 overlap (same consecutive-day technique). #4 is a threshold variation of #1.
- #2 needs a defined range (for example, min to max of the invoice numbers, or a range you specify).

---

## 2. Window Functions (Advanced, 5 exercises)

| # | Problem | Difficulty |
|---|---------|-----------|
| 6 | Find the top 3 highest-paid employees in each department, including ties. | Hard |
| 7 | Calculate a 3-month moving average of sales. | Hard |
| 8 | Find customers whose spending increased every month for 3 consecutive months. | Expert |
| 9 | Find the first and last transaction for each customer. | Hard |
| 10 | Calculate running totals and identify when cumulative sales exceed a target. | Expert |

**Notes:**
- #6 is ambiguous. It can mean the top 3 distinct salary values (`DENSE_RANK`) or the top 3 rows plus anyone tied with the 3rd (`RANK`). State which rule you use.
- #9 has ties when two transactions share the same date. Define a tie-breaker (for example, transaction ID).

---

## 3. Recursive CTE (Advanced, 5 exercises)

| # | Problem | Difficulty |
|---|---------|-----------|
| 11 | Retrieve all employees under a particular manager, including all hierarchy levels. | Hard |
| 12 | Calculate the depth and full organizational path of each employee. | Hard |
| 13 | Find the total number of subordinates for every manager. | Expert |
| 14 | Detect circular references in an employee hierarchy. | Expert |
| 15 | Find all possible paths between two nodes in a directed graph. | Expert |

**Notes:**
- #14 and #15: a recursive CTE on cyclic data hits SQL Server's default `MAXRECURSION` (100) or loops. Handle cycles explicitly.

---

## 4. Complex Joins (Advanced, 5 exercises)

| # | Problem | Difficulty |
|---|---------|-----------|
| 16 | Find overlapping employee project periods. | Hard |
| 17 | Find employees working on multiple projects simultaneously. | Hard |
| 18 | Find customers who purchased the same product more than once within 30 days. | Hard |
| 19 | Find products that have never been purchased together. | Expert |
| 20 | Match each transaction to the most recent applicable price record. | Expert |

**Notes:**
- #18 is ambiguous. It can mean any two purchases of the same product within 30 days of each other, or 3+ purchases inside one 30-day window. Pick one and state it.

---

## 5. Relational Division (Advanced, 5 exercises)

| # | Problem | Difficulty |
|---|---------|-----------|
| 21 | Find customers who purchased ALL products in a specified category. | Hard |
| 22 | Find students who enrolled in ALL required courses. | Hard |
| 23 | Find employees who possess ALL required skills for a position. | Hard |
| 24 | Find suppliers who can provide ALL required materials for a project. | Expert |
| 25 | Find customers who purchased every product purchased by a specific customer. | Expert |

---

## 6. Advanced Aggregation (Advanced, 5 exercises)

| # | Problem | Difficulty |
|---|---------|-----------|
| 26 | Generate sales totals by year, quarter, month, and grand total using ROLLUP. | Hard |
| 27 | Generate all combinations of regional, product, and monthly sales using CUBE. | Hard |
| 28 | Calculate multiple conditional aggregates in one query. | Hard |
| 29 | Compare each department's sales against company and regional totals. | Expert |
| 30 | Find the top-selling product per region while also calculating category subtotals. | Expert |

---

## Workflow

1. Build the sample schema (or use your own).
2. Pick the next exercise in [SQL_PRACTICE_TRACKER.md](./SQL_PRACTICE_TRACKER.md).
3. Write the T-SQL and submit it for review.
4. Update the tracker status and notes.
