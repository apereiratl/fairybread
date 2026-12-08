# Changelog

All notable changes to `Tirion.FairyBread` are documented here. This fork picks up from [benmccallum/fairybread](https://github.com/benmccallum/fairybread), which is no longer published; versions before 13.1.0 are that project's history.

## 13.3.0

### Fixed

- Introspection types (such as `__Type.fields(includeDeprecated: Boolean)`) are now skipped by the validation middleware injector, so registering an implicit validator for a scalar like `bool` no longer attaches validation middleware to introspection fields.
- Service scopes created for `IRequiresOwnScopeValidator` validators are now disposed immediately if resolving or constructing the validator throws, instead of leaking.
- Own-scope validators now dispose `IAsyncDisposable` service scopes asynchronously via `DisposeAsync`, avoiding sync-over-async disposal for scoped dependencies like EF Core's `DbContext`.
- Duplicate DI registrations of the same validator type are now deduplicated in `DefaultValidatorRegistry` so the validator runs once per argument instead of once per registration.

### Changed

- Raised the minimum `HotChocolate.Types` dependency from `16.6.0` to `16.7.8`, moving past the December 2026 HotChocolate security advisories (`GHSA-q2px-7f9g-m4f2`, `GHSA-gv3f-vccx-f644`, and related `< 16.7.8` advisories) while remaining compatible with both `16.7.8` and `16.8.x` applications.
- Reduced per-request allocations in `ValidationMiddleware`: switched `InvokeAsync` to `ValueTask`, lazily allocated validator and error lists, skipped validator resolution and scope creation for omitted/null arguments, and shared the middleware configuration instance across schemas.

### Added

- Support for `net11.0` alongside `net8.0`, `net9.0`, and `net10.0`.
- `[Validate]` now allows multiple attributes on the same parameter (`AllowMultiple = true`).

## 13.2.0

Published as 13.2.0-rc.1 first and validated against a production schema before release.

### Fixed

- Enum arguments declared by schema type, e.g. `.Type<EnumType<Colour>>()`, were never validated. The runtime type resolver had branches for lists, input objects and scalars but none for enums, so no validator was ever matched and no middleware attached. Same silent failure mode as the scalar bug in 13.1.1.

### Changed

- Argument runtime types now resolve from the GraphQL type via `ITypeCompletionContext.TryGetType` and `ITypeDefinition.RuntimeType`, instead of reflecting over HotChocolate's generic base types. This is public API on `HotChocolate.Types.Abstractions`, so the library no longer depends on `HotChocolate.Internal` at all, and a change like the `ScalarType<T>` to `ScalarType<T, TLiteral>` move can no longer silently disable validation.
- Misconfiguration now throws `FairyBreadException` rather than a bare `Exception`, so it can be caught separately from HotChocolate, FluentValidation and your own validator exceptions. This replaces the `InvalidOperationException` introduced in 13.1.1 for factory-registered validators.
- The package now ships XML documentation, so consumers get IntelliSense.

### Added

- `IFairyBreadOptions.IncludeAttemptedValueInErrors`. Set it to `false` to keep the rejected input out of validation errors, for arguments carrying credentials or personal data. Also strips `PropertyValue` from `formattedMessagePlaceholderValues`, which otherwise carries the same value. Defaults to `true`, so error shape is unchanged unless you opt in.

### Removed

- Two schema-service bridge registrations that nothing resolved from. Field middleware is constructed from `IResolverContext.Services`, so `IValidatorProvider` and `IValidationErrorsHandler` come from request services; only `IFairyBreadOptions` and `IValidatorRegistry` are read from schema services.

## 13.1.1

### Fixed

- **Validation was silently skipped** for arguments whose type is declared by schema type rather than by resolver parameter, e.g. `.Type<StringType>()`, `.Type<NonNullType<BooleanType>>()`, `[GraphQLType(typeof(StringType))]`, and custom scalars. HotChocolate 16 declares `BooleanType` and `StringType` against `ScalarType<TRuntime, TLiteral>`, while the runtime type resolver only matched `ScalarType<TRuntime>`, so it could not resolve the type and attached no validation middleware. No error or warning was raised. Arguments bound directly to a resolver parameter were unaffected.
- Service scopes created for `IRequiresOwnScopeValidator` validators leaked if resolving a later validator threw, because the collection happened outside the `try`.
- Validators registered as a built instance, e.g. `AddSingleton<IValidator<T>>(validator)`, crashed at request time with `ArgumentNullException` because only `ImplementationType` was consulted. The concrete type is now recovered from the instance.
- Factory-registered validators, e.g. `AddTransient<IValidator<T>>(_ => new V())`, still aren't supported, since the concrete type can't be known without invoking the factory, but they now fail with an explanatory error instead of an opaque `ArgumentNullException`.

## 13.1.0

First release of this fork, published as `Tirion.FairyBread`.

**Deprecated on nuget.org – use 13.1.1 or later.** This version contains the scalar validation bug described above.

### Changed

- Supports HotChocolate 16.6.0 and FluentValidation 12.1.1, targeting net8.0, net9.0 and net10.0.
- Published as `Tirion.FairyBread`. The assembly name and namespace remain `FairyBread`, so moving from the original package is a one-line change to your `PackageReference`.
