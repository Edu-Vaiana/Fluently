# Fluently instructions

## REST API

- Use plural nouns in kebab-case for resources. Put IDs in the path and filters in the query string, for example `GET /api/jobs/{id}` and `GET /api/translators?name=Ana`.
- Match the HTTP method and status code to the operation. Return `201 Created` with a `Location` header for a new resource and `204 No Content` for an update with no response body.
- Use typed responses. In controllers, use `ActionResult<T>` when an action can return a value or an error. Expose only the fields in the API contract.
- For required status query parameters, use model binding with a query DTO containing a nullable enum marked with `[Required]` and `[EnumDataType]`.
- Return `ProblemDetails` or `ValidationProblemDetails` for errors, not strings or anonymous objects. Use `400` for invalid input, `404` for a missing resource and `409` for a state conflict. Let the shared exception handler handle unexpected failures.
- For database-backed lists, apply filters before loading results. If paging is needed, use a stable order, cap the page size on the server and allow only supported sort fields. Pass the request cancellation token to asynchronous queries.

## Future Blazor WebAssembly client

- Let pages coordinate navigation and data loading. Give each child component a focused task, pass data through parameters and report changes through callbacks.
- Keep state with the component that owns it. Show loading, empty, error and success states. Disable submit while a request is in progress and use normal form submission for Enter.
- Cancel pending requests when the component is disposed or a newer request replaces them. Pass the cancellation token to HTTP calls. Ignore expected cancellation, and do not let stale results overwrite newer state.
- Use the HTTP API for data access. Keep database queries and business rules on the server. Display useful validation messages from API errors.

## Tests

- Keep unit tests and integration tests in separate projects. Test business rules in isolation. For integration tests, exercise the HTTP API with an isolated in-memory SQLite database and keep its connection open for the test.
- Name tests `MethodName_StateUnderTest_ExpectedBehavior`, for example `TryChangeStatus_NewJobCannotSkipInProgress_ReturnsFalse`.
- Mark the three sections of each test with `// Arrange`, `// Act` and `// Assert`.
