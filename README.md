# BuildingBlock.Http.Sdk

Pacote NuGet [`BuildingBlocks.Http`](src/BuildingBlocks.Http/README.md): clients HTTP com DI, resiliência, correlation id, autenticação, logging e Result pattern.

A documentação completa do pacote está em [`src/BuildingBlocks.Http/README.md`](src/BuildingBlocks.Http/README.md).

## Comandos

```bash
dotnet build
dotnet test
dotnet pack -c Release                         # gera .nupkg e .snupkg em artifacts/packages
dotnet pack -c Release -p:VersionSuffix=preview.1
```
