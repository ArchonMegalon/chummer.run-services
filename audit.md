# Audit — hub

- Generated: 2026-03-08T08:51:33+01:00
- Repo root: /docker/chummercomplete/chummer.run-services
- Design doc expected: chummer-run-services.design.v2.md

## Solutions
Chummer.Run.sln
Chummer.sln
Chummer/Chummer.sln
Translator/Translator.sln

## Projects
Chummer.Api/Chummer.Api.csproj
Chummer.Run.AI/Chummer.Run.AI.csproj
Chummer.Run.Api/Chummer.Run.Api.csproj
Chummer.Run.Contracts/Chummer.Run.Contracts.csproj
Chummer.Run.Identity/Chummer.Run.Identity.csproj
Chummer.Run.Registry/Chummer.Run.Registry.csproj
Chummer/Chummer.csproj
ChummerDataViewer/ChummerDataViewer.csproj
ChummerHub/ChummerHub.csproj
Plugins/ChummerHub.Client/ChummerHub.Client.csproj
Plugins/ChummerHub.Client/OidcClient/IdentityTokenValidator/IdentityTokenValidator.csproj
Plugins/ChummerHub.Client/OidcClient/OidcClient/OidcClient.csproj
Plugins/SamplePlugin/SamplePlugin.csproj
TextblockConverter/Textblock-Converter.csproj
Translator/Translator.csproj

## Top-level directories
.git
.github
Chummer
Chummer.Api
Chummer.Run.AI
Chummer.Run.Api
Chummer.Run.Contracts
Chummer.Run.Identity
Chummer.Run.Registry
ChummerDataViewer
ChummerHub
Docker
Plugins
TextblockConverter
Translator
docs
git
scripts
settings
tests

## Key instruction files
present: instructions.md
present: .agent-memory.md
present: AGENT_MEMORY.md
present: AGENTS.md
present: chummer-run-services.design.v2.md

## Recommendation
Keep the clean-room boundary. Build contracts-first APIs and async service orchestration.
