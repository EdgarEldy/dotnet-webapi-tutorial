FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY DotnetWebApiTutorial.sln ./
COPY src/DotnetWebApiTutorial/DotnetWebApiTutorial.csproj src/DotnetWebApiTutorial/
COPY tests/DotnetWebApiTutorial.Tests/DotnetWebApiTutorial.Tests.csproj tests/DotnetWebApiTutorial.Tests/
RUN dotnet restore DotnetWebApiTutorial.sln

COPY src/DotnetWebApiTutorial/ src/DotnetWebApiTutorial/
RUN dotnet publish src/DotnetWebApiTutorial/DotnetWebApiTutorial.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app ./

ENTRYPOINT ["dotnet", "DotnetWebApiTutorial.dll"]
