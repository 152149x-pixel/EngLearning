# AI Provider Switching Frontend Contract

This document covers the current OpenAI-compatible provider behavior.

## Default Provider

- `GET /api/ai/settings` returns `userSettings.providers`.
- If the user has not saved AI settings yet, the first provider is initialized from the server `OpenAI` configuration.
- If the server `OpenAI` configuration has an API key, the first provider returns `hasApiKey: true` and a masked key.
- The raw API key is never returned to the frontend.

## Switching

- The active provider is `userSettings.selectedProviderId`.
- To switch providers, send `PUT /api/ai/settings` with:
  - `selectedProviderId`: the provider id to use now
  - `providers`: the full provider list currently shown in the UI
- The backend persists the selected provider and all future AI generation calls use that provider first.
- If the selected provider has no API key, the backend falls back to the server-managed official/system default provider.

## Max Tokens

- `maxTokens` accepts `200` to `24000`.
