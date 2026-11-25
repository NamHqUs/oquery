# SQL Server Practice Tracker

Companion to [SQL_PRACTICE_QUESTIONS.md](./SQL_PRACTICE_QUESTIONS.md).

**Status legend:** `[ ]` not started, `[~]` in progress, `[x]` done (correct on review), `[!]` needs rework

**Progress:** 0 / 30 done

---

## 1. Gaps and Islands

| Done | # | Problem | Difficulty | Date | Attempts | Review notes |
|------|---|---------|-----------|------|----------|--------------|
| [ ] | 1 | Longest consecutive activity days per employee | Hard | | | |
| [ ] | 2 | Missing invoice numbers in a sequence | Hard | | | |
| [ ] | 3 | Group consecutive transaction IDs into ranges | Hard | | | |
| [ ] | 4 | Employees with at least 5 consecutive days | Hard | | | |
| [ ] | 5 | Periods when inventory quantity stayed unchanged | Expert | | | |

## 2. Window Functions

| Done | # | Problem | Difficulty | Date | Attempts | Review notes |
|------|---|---------|-----------|------|----------|--------------|
| [ ] | 6 | Top 3 highest-paid per department, including ties | Hard | | | |
| [ ] | 7 | 3-month moving average of sales | Hard | | | |
| [ ] | 8 | Customers whose spending rose 3 consecutive months | Expert | | | |
| [ ] | 9 | First and last transaction per customer | Hard | | | |
| [ ] | 10 | Running totals and when cumulative sales exceed target | Expert | | | |

## 3. Recursive CTE

| Done | # | Problem | Difficulty | Date | Attempts | Review notes |
|------|---|---------|-----------|------|----------|--------------|
| [ ] | 11 | Employees under a manager, all levels | Hard | | | |
| [ ] | 12 | Depth and full organizational path per employee | Hard | | | |
| [ ] | 13 | Total subordinates per manager | Expert | | | |
| [ ] | 14 | Detect circular references in hierarchy | Expert | | | |
| [ ] | 15 | All paths between two nodes in a directed graph | Expert | | | |

## 4. Complex Joins

| Done | # | Problem | Difficulty | Date | Attempts | Review notes |
|------|---|---------|-----------|------|----------|--------------|
| [ ] | 16 | Overlapping employee project periods | Hard | | | |
| [ ] | 17 | Employees on multiple projects simultaneously | Hard | | | |
| [ ] | 18 | Same product purchased more than once within 30 days | Hard | | | |
| [ ] | 19 | Products never purchased together | Expert | | | |
| [ ] | 20 | Match each transaction to most recent applicable price | Expert | | | |

## 5. Relational Division

| Done | # | Problem | Difficulty | Date | Attempts | Review notes |
|------|---|---------|-----------|------|----------|--------------|
| [ ] | 21 | Customers who bought ALL products in a category | Hard | | | |
| [ ] | 22 | Students enrolled in ALL required courses | Hard | | | |
| [ ] | 23 | Employees with ALL required skills for a position | Hard | | | |
| [ ] | 24 | Suppliers providing ALL required materials for a project | Expert | | | |
| [ ] | 25 | Customers who bought everything a specific customer bought | Expert | | | |

## 6. Advanced Aggregation

| Done | # | Problem | Difficulty | Date | Attempts | Review notes |
|------|---|---------|-----------|------|----------|--------------|
| [ ] | 26 | Sales totals by year, quarter, month, grand total (ROLLUP) | Hard | | | |
| [ ] | 27 | Regional, product, monthly combinations (CUBE) | Hard | | | |
| [ ] | 28 | Multiple conditional aggregates in one query | Hard | | | |
| [ ] | 29 | Department sales vs company and regional totals | Expert | | | |
| [ ] | 30 | Top-selling product per region with category subtotals | Expert | | | |

---

## Setup Checklist

- [ ] Decide on sample schema (generated sample DB or own schema)
- [ ] Create sample database in SQL Server
- [ ] Load test data with duplicates, NULLs, and gaps

## Open Clarifications

- [ ] #6: DENSE_RANK (distinct salaries) or RANK (rows with ties)?
- [ ] #2: Range for missing invoice numbers?
- [ ] #9: Tie-breaker for same-day transactions?
- [ ] #18: "within 30 days" means pairwise or inside one window?
