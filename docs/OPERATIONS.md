# Operations

## Health

- `GET /health/live` — process up
- `GET /health/ready` — DB readiness
- `GET /api/version` — version / commit / build time
- `GET /api/operations` — queues, mailbox, failed tasks, source health
- `GET /api/operations/release-readiness` — Ready / Warning / Blocked checklist
- `GET /api/operations/alerts` — deduplicated operational alerts

## Alerts

Deduplicated by fingerprint. Types include mailbox sync failure, backup failure, background job failure.

Actions: acknowledge / resolve (Owner/Admin).

## Safe defaults

Keep these unless a controlled go-live checklist says otherwise:

```
ApplicationAutomation__ExternalSubmissionEnabled=false
ProductionTest__Enabled=true
Mailbox__AutoConfirmOutcomes=false
Database__AutoMigrate=false
```

`ProductionTestMode` forces external submission off regardless of other flags.

## Kill switches

1. `ExternalSubmissionEnabled=false` — master disable
2. `ProductionTest__Enabled=true` — soak mode override
3. `AutoSubmitEnabled=false` — unattended submit off
4. `DryRunByDefault=true` — dry run unless explicit submit API + gate allows
