# Bygger webbsidan och servern var för sig. Den färdiga imagen innehåller bara det som behövs för att köra Kvitt.
FROM node:22-alpine AS client
WORKDIR /kvitt/client
# Paketen först, så att Docker kan återanvända lagret när bara koden ändras.
COPY client/package.json client/package-lock.json ./
RUN npm ci
COPY exempel /kvitt/exempel
COPY client .
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS server
WORKDIR /kvitt
COPY src/Kvitt.Core/Kvitt.Core.csproj src/Kvitt.Core/
COPY src/Kvitt.Api/Kvitt.Api.csproj src/Kvitt.Api/
RUN dotnet restore src/Kvitt.Api
COPY src src
RUN dotnet publish src/Kvitt.Api --no-restore -o /app

# Inte alpine: den saknar svenska talformat som standard.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=server /app .
COPY --from=client /kvitt/client/dist wwwroot
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000
# En vanlig användare, inte root.
USER $APP_UID
ENTRYPOINT ["dotnet", "Kvitt.Api.dll"]
