# Google OAuth (Gmail read-only)

## Scopes

JobAgent requests `https://www.googleapis.com/auth/gmail.readonly` only (plus offline refresh).

It does **not** request send, modify, or delete permissions.

## Configuration

```bash
Mailbox__Enabled=true
Mailbox__GoogleClientId=...
Mailbox__GoogleClientSecret=...
Mailbox__AutoConfirmOutcomes=false
```

Redirect URI must be HTTPS in production, for example:

`https://jobs.example.com/api/mailbox/google/callback`

Register the same URI in Google Cloud Console.

## Flow

1. Owner/Operator opens Mailbox → Connect Google.
2. Browser redirects to Google consent.
3. Callback exchanges the code, encrypts the refresh token with ASP.NET Data Protection, and stores `MailboxConnection`.
4. Hangfire / Sync Now performs incremental sync using Gmail history when a cursor exists; otherwise initial lookback (`Mailbox__InitialLookbackDays`).

## Persistence

Mount `DataProtection__KeysPath` (default `/app/dp-keys`) as a durable volume. Without it, container restarts make encrypted refresh tokens unreadable.

## Testing

Automated tests use the Mock provider. Live Gmail OAuth is only validated when real credentials are present.
