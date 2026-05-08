# Article Generation Frontend Contract

This document covers the updated article/dialogue generation flow for using up to 100 selected words or phrases.

## Main Requirements

- Article generation accepts 1 to 100 selected word or phrase ids.
- Every generated content block must include every selected English word or phrase at least once.
- If `outputMode` is `both`, both the article and the dialogue are required to include every selected item.
- Every generated article/dialogue request should send a `length` value.
- AI provider `maxTokens` now accepts up to `25600`; extra-long article generation may automatically use a larger budget when many selected words or phrases are included.
- Supported length values:
  - `short`: short article/dialogue
  - `medium`: medium article/dialogue
  - `long`: long article/dialogue
  - `extra_long`: extra-long article/dialogue

## Preview Generation

`POST /api/articles/generate`

The preview endpoint generates content but does not persist it.

Request:

```json
{
  "wordIds": [101, 102, 103],
  "topic": "campus life",
  "level": null,
  "paragraphs": null,
  "length": "medium",
  "outputMode": "both",
  "genre": "daily conversation",
  "difficultyLevel": 2
}
```

Fields:

- `wordIds`: required, 1 to 100 ids from the user's drawn words. These may be single words or phrase entries.
- `topic`: optional topic hint.
- `level`: optional display label. Usually leave `null` and use `difficultyLevel`.
- `paragraphs`: optional legacy override. Prefer `length`; if `paragraphs` is set, backend still honors it as the structural target.
- `length`: required for new UI. Use `short`, `medium`, `long`, or `extra_long`.
- `outputMode`: `article`, `dialogue`, or `both`.
- `genre`: optional genre/style hint.
- `difficultyLevel`: `1` to `4`.

Response:

```json
{
  "articleId": 0,
  "title": "A Day of Small Decisions",
  "outputMode": "both",
  "topic": "campus life",
  "genre": "daily conversation",
  "level": "Level 2 - Elementary",
  "difficultyLevel": 2,
  "length": "medium",
  "article": {
    "content": "...",
    "translation": "...",
    "sentenceAnalyses": []
  },
  "dialogue": {
    "content": "...",
    "translation": "...",
    "sentenceAnalyses": []
  },
  "words": [],
  "openAiResponseId": "optional-provider-response-id",
  "createdAt": "2026-05-06T10:00:00Z"
}
```

Notes:

- `articleId` is `0` for preview content.
- If the model omits a selected word or phrase, the backend returns `502` with a message listing missing items.

## Save Preview

`POST /api/articles/save`

Use this after the user approves a preview.

Request:

```json
{
  "title": "A Day of Small Decisions",
  "outputMode": "both",
  "topic": "campus life",
  "genre": "daily conversation",
  "level": "Level 2 - Elementary",
  "difficultyLevel": 2,
  "length": "medium",
  "article": {
    "content": "...",
    "translation": "...",
    "sentenceAnalyses": []
  },
  "dialogue": {
    "content": "...",
    "translation": "...",
    "sentenceAnalyses": []
  },
  "words": [],
  "openAiResponseId": "optional-provider-response-id"
}
```

Response shape is the same as preview, but `articleId` is the saved article id.

## List Articles

`GET /api/articles`

Each item now includes `length`:

```json
{
  "id": 12,
  "title": "A Day of Small Decisions",
  "topic": "campus life",
  "level": "Level 2 - Elementary",
  "difficultyLevel": 2,
  "length": "medium",
  "outputMode": "both",
  "genre": "daily conversation",
  "createdAt": "2026-05-06T10:00:00Z"
}
```

## Get Article Detail

`GET /api/articles/{articleId}`

The detail response also includes `length` with the same values.

## Frontend UI Guidance

- Word selector should allow up to 100 selected items.
- Use label text like `选择要包含的单词或词组（最多100个）`.
- Add a required article length selector with four options:
  - 短篇 -> `short`
  - 中篇 -> `medium`
  - 长篇 -> `long`
  - 超长篇 -> `extra_long`
- Pass `length` in both preview and save requests.
- Display `length` in article cards/detail metadata so users can see how long the generated material is.
