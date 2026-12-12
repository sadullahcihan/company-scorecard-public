# ADR 0001 — nArchitecture structure with NArchitecture.Core 2.0 on .NET 10

- Status: Accepted
- Date: 2026-12-06

## Context
The domain brief fixes the stack: .NET backend, React frontend, PostgreSQL, multi-tenant SaaS. The
team chose **nArchitecture** (kodlamaio-projects) as the backend foundation: Clean Architecture layers
(Domain, Application, Persistence, Infrastructure, WebAPI), CQRS, per-feature business rules,
pipeline behaviors, repository/unit of work, JWT security. Research at bootstrap found two lines:
- The **starter project** targets **net8.0** with MediatR 12.2, AutoMapper 13.0.1 and Core packages
  1.0.x; its README describes SQL Server and ships Redis, Elasticsearch, OTP and YAML localization.
  **.NET 8 support ended on 2026-11-10.**
- **`NArchitecture.Core.*` 2.0** (released 2026-10-23) targets **net10.0**; MediatR is replaced by
  `NArchitecture.Core.Mediator` and AutoMapper by **Mapperly** (source-generated mapping). It is a
  breaking major; the starter project has not moved to it.
- MediatR ≥ 13 and newer AutoMapper versions are commercially licensed.

## Decision
Build the backend on nArchitecture's layer structure and patterns using the **`NArchitecture.Core.*`
2.0 packages on net10.0** (its own mediator, Mapperly), with EF Core + Npgsql. The starter project is
a reference for structure, not cloned. Redis, Elasticsearch, OTP and YAML localization stay out of v1.

## Consequences
- + Supported runtime (.NET 10 LTS) and the maintained line of the framework.
- + No dependency on MediatR or AutoMapper, so no future licence decision there; Mapperly maps at
  compile time, so an unmapped member is a build diagnostic, not a silent default.
- − 2.0 is a fresh major (~6 weeks old at decision time) with little community usage; examples and
  the starter still show 1.x APIs, so code cannot be copied from the starter as-is.
- − Versions must be pinned exactly (known trap T-8); the walking skeleton must prove the packages
  end to end on .NET 10 + Npgsql before the first feature.

## Alternatives considered
- **Starter as-is on net8.0 (Core 1.x, MediatR 12, AutoMapper 13)** — rejected: .NET 8 is out of support.
- **Starter retargeted to net10.0 with Core 1.x** — chosen first in the bootstrap interview, then
  corrected by the team the same day: it keeps packages written for .NET 8 and frozen
  MediatR/AutoMapper versions.
- **Plain ASP.NET Core + ASP.NET Identity** — not chosen: the team standardizes on nArchitecture.

## Revisit triggers
- The walking skeleton shows a Core 2.0 package failing on .NET 10 or with Npgsql (→ R-13; fallback:
  the 1.x line retargeted to net10.0).
- A security advisory against a `NArchitecture.Core.*` 2.x package, or the line stops being maintained.
