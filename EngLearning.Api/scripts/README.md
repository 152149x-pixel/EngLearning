# SQL word-bank import

Use `generate-wordbank-import-sql.ps1` to generate a SQL script that:

- deletes existing records in `word_libraries`
- recreates libraries from a word-bank folder
- inserts all words into `words`

Example:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\generate-wordbank-import-sql.ps1 `
  -SourceDirectory .\wordbanks `
  -OutputFile .\scripts\import-wordbanks.sql `
  -Recursive $true
```

Then execute the generated SQL file with your MySQL client.
