FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

COPY backend/src/SmartFinanceTracker.Api/*.csproj ./backend/src/SmartFinanceTracker.Api/
RUN dotnet restore ./backend/src/SmartFinanceTracker.Api/SmartFinanceTracker.Api.csproj

COPY backend/src/SmartFinanceTracker.Api/ ./backend/src/SmartFinanceTracker.Api/
RUN dotnet publish ./backend/src/SmartFinanceTracker.Api/SmartFinanceTracker.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
EXPOSE 8080
ENTRYPOINT ["dotnet", "SmartFinanceTracker.Api.dll"]
