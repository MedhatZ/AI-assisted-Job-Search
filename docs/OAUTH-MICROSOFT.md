# Microsoft OAuth (Graph Mail.Read)

## Scopes

`Mail.Read offline_access User.Read`

## Configuration

```bash
Mailbox__Enabled=true
Mailbox__MicrosoftClientId=...
Mailbox__MicrosoftClientSecret=...
```

Callback example:

`https://jobs.example.com/api/mailbox/microsoft/callback`

## Sync

Uses Microsoft Graph delta queries. The delta link is stored in `MailboxConnection.SyncCursor`.

If the delta token is invalid, reconnect / clear cursor and perform a bounded lookback.

## Status

OAuth start/callback/refresh and delta sync are implemented in code. Live validation requires a configured Azure AD app registration and is marked NOT RUN when secrets are absent.
