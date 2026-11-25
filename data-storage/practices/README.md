# SQL Server Practice Database

Each exercise in [SQL_PRACTICE_QUESTIONS.md](./SQL_PRACTICE_QUESTIONS.md) has its own folder with:

- `README.md`: the problem, rules and assumptions, the technique, an example with expected output, and a reference solution for validation.
- `setup.sql`: creates the `Practice` database if needed, then seeds only the sample data for that question into the `dbo` schema. Each setup drops and recreates its own tables, so it can be re-run.

## Setup

1. Create the database (optional; each setup script also creates it if missing):

   ```powershell
   sqlcmd -S localhost -E -i 00-create-practice-database.sql
   ```

2. Run the setup for a question, for example Q01:

   ```powershell
   sqlcmd -S localhost -E -i gaps-and-islands\q01-longest-consecutive-activity-days\setup.sql
   ```

3. Write your query, then compare it with the reference solution in that question's README.

## Index

### 1. Gaps and Islands

| # | Question | Difficulty |
|---|----------|-----------|
| 1 | [Longest consecutive activity days per employee](./gaps-and-islands/q01-longest-consecutive-activity-days/README.md) | Hard |
| 2 | [Missing invoice numbers in a sequence](./gaps-and-islands/q02-missing-invoice-numbers/README.md) | Hard |
| 3 | [Group consecutive transaction IDs into ranges](./gaps-and-islands/q03-consecutive-transaction-ranges/README.md) | Hard |
| 4 | [Employees who worked at least 5 consecutive days](./gaps-and-islands/q04-five-consecutive-workdays/README.md) | Hard |
| 5 | [Periods when inventory quantity remained unchanged](./gaps-and-islands/q05-unchanged-inventory-periods/README.md) | Expert |

### 2. Window Functions

| # | Question | Difficulty |
|---|----------|-----------|
| 6 | [Top 3 highest-paid per department, including ties](./window-functions/q06-top-3-salary-with-ties/README.md) | Hard |
| 7 | [3-month moving average of sales](./window-functions/q07-three-month-moving-average/README.md) | Hard |
| 8 | [Customers whose spending rose three consecutive months](./window-functions/q08-three-month-spending-increase/README.md) | Expert |
| 9 | [First and last transaction per customer](./window-functions/q09-first-and-last-transaction/README.md) | Hard |
| 10 | [Running totals and when cumulative sales exceed target](./window-functions/q10-running-total-target/README.md) | Expert |

### 3. Recursive CTE

| # | Question | Difficulty |
|---|----------|-----------|
| 11 | [Employees under a manager, all levels](./recursive-cte/q11-employees-under-manager/README.md) | Hard |
| 12 | [Depth and full organizational path per employee](./recursive-cte/q12-depth-and-org-path/README.md) | Hard |
| 13 | [Total subordinates per manager](./recursive-cte/q13-subordinate-counts/README.md) | Expert |
| 14 | [Detect circular references in hierarchy](./recursive-cte/q14-detect-cycles/README.md) | Expert |
| 15 | [All paths between two nodes in a directed graph](./recursive-cte/q15-all-paths-directed-graph/README.md) | Expert |

### 4. Complex Joins

| # | Question | Difficulty |
|---|----------|-----------|
| 16 | [Overlapping employee project periods](./complex-joins/q16-overlapping-project-periods/README.md) | Hard |
| 17 | [Employees on multiple projects simultaneously](./complex-joins/q17-simultaneous-projects/README.md) | Hard |
| 18 | [Same product purchased more than once within 30 days](./complex-joins/q18-repeat-purchase-30-days/README.md) | Hard |
| 19 | [Products never purchased together](./complex-joins/q19-never-bought-together/README.md) | Expert |
| 20 | [Match each transaction to most recent applicable price](./complex-joins/q20-most-recent-price/README.md) | Expert |

### 5. Relational Division

| # | Question | Difficulty |
|---|----------|-----------|
| 21 | [Customers who bought ALL products in a category](./relational-division/q21-all-products-in-category/README.md) | Hard |
| 22 | [Students enrolled in ALL required courses](./relational-division/q22-all-required-courses/README.md) | Hard |
| 23 | [Employees with ALL required skills for a position](./relational-division/q23-all-required-skills/README.md) | Hard |
| 24 | [Suppliers providing ALL required materials for a project](./relational-division/q24-suppliers-all-materials/README.md) | Expert |
| 25 | [Customers who bought everything a specific customer bought](./relational-division/q25-same-products-as-customer/README.md) | Expert |

### 6. Advanced Aggregation

| # | Question | Difficulty |
|---|----------|-----------|
| 26 | [Sales totals by year, quarter, month, grand total (ROLLUP)](./advanced-aggregation/q26-rollup-period-totals/README.md) | Hard |
| 27 | [Regional, product, monthly combinations (CUBE)](./advanced-aggregation/q27-cube-region-product-month/README.md) | Hard |
| 28 | [Multiple conditional aggregates in one query](./advanced-aggregation/q28-conditional-aggregates/README.md) | Hard |
| 29 | [Department sales vs company and regional totals](./advanced-aggregation/q29-department-vs-region-company/README.md) | Expert |
| 30 | [Top-selling product per region with category subtotals](./advanced-aggregation/q30-top-product-per-region-subtotals/README.md) | Expert |

## Assumptions for open questions

The tracker lists four open clarifications. The READMEs use these defaults:

- **#2 (missing invoices):** the range is the MIN to MAX of the table.
- **#6 (top 3 salaries):** `RANK` (rows with ties). `DENSE_RANK` is noted as the alternative.
- **#9 (first and last):** ties on date are broken by `TransactionId`.
- **#18 (30 days):** pairwise, any two orders of the same product at most 30 days apart.
