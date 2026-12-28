# Un solo archivo para los dos hosts: se elige con --target api o --target web.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS compilacion
WORKDIR /codigo
COPY global.json nuget.config Directory.Build.props ./
COPY src src
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/GestionPedidos.Api -c Release -o /publicado/api \
    && dotnet publish src/GestionPedidos.Web -c Release -o /publicado/web

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080
# Usuario sin privilegios incluido en la imagen.
USER $APP_UID

FROM base AS api
COPY --from=compilacion /publicado/api .
ENTRYPOINT ["dotnet", "GestionPedidos.Api.dll"]

FROM base AS web
COPY --from=compilacion /publicado/web .
ENTRYPOINT ["dotnet", "GestionPedidos.Web.dll"]
