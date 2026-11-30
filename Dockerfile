# Build the ASP.NET Core API and static web app, then run on Render or any Docker host.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Lanchonete.Api.csproj ./
RUN dotnet restore ./Lanchonete.Api.csproj
COPY . ./
RUN dotnet publish ./Lanchonete.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} dotnet Lanchonete.Api.dll"]
