## Branch

<!-- e.g. feature/core-architecture -->

## Task checklist

<!-- Copy the relevant section's checklist from README.md and check off each item. -->

- [ ]

## Commit summary

<!-- One line per commit, summarizing what changed and why. -->

## Test checklist

- [ ] Unit tests pass
- [ ] Integration tests pass
- [ ] E2E tests pass
- [ ] `dotnet test` is green on the whole solution

## Code review checklist

- [ ] No business logic in controllers/endpoints
- [ ] DTOs are validated (FluentValidation)
- [ ] Endpoints return `ApiResponse<T>` (or `ApiResponse<PageResponse<T>>` for lists)
- [ ] Commits are atomic (one commit per file added or modified) and follow Conventional Commits
