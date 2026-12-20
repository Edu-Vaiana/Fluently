---
description: C# code rules - style, time (UTC and TimeProvider), where model/record/enum types live, result types and helpers, comments. Read before writing or changing any C# or Razor code.
paths: **/*.cs, **/*.razor
---

# C# code rules

## Style
- Primary constructors for DI in handlers, services and specs. `var` when the type is obvious. `nameof(...)` in exceptions. Pass `CancellationToken` through async calls.
- A parameter list that spans several lines has one parameter per line.
- Expression-bodied properties for exposing a field or primary-constructor parameter: `public T Value => value;`.
- Assign a query, specification or use case to a named local before passing it to MediatR, a repository or a UI helper; don't construct it inline in the call.
- Extension members are C# 14 `extension(Foo foo) { ... }` blocks. No new `this Foo foo` methods; when you add to an old-style class, convert it (examples: `ZoneEnumExtensions`, `IdentZoneTypeExtensions`).
- No domain extensions on `string` or other primitives. Use `StringComparer.OrdinalIgnoreCase` and normalize input where it enters the system.

## Model, record and enum files
- A model used by one query, specification or calculator lives at the bottom of that file. Reading it in the caller is not reuse.
- Once a second producer or consumer uses it, move it to `<Feature>/Models/<Type>.cs`. Shared API models live in `TranslationManagement.Api/Models/` under `TranslationManagement.Api.Models`. A main model and its child records may share a file.
- Enums get their own file with their extension class. Keep shared API enums alongside the models in `TranslationManagement.Api.Models`.

## Result types, calculations and helpers
- Non-private methods return named types, not tuples or `Func`/delegates.
- Formulas go in a `Calculations` class, not in model factories or repeated across handlers.
- Keep a helper private until it has a second consumer. Remove a parameter every caller passes with the same value.
- Reuse existing domain rules. Shared status lists live with the enum in `SerialStatusEnumExtensions`.

## Comments

- A comment never says what the code does or which task, PR or caller it was added for.
- Resource keys are English; only `.resx` values are localized.
