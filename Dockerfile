FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/NFMS.Domain/NFMS.Domain.csproj src/NFMS.Domain/
COPY src/NFMS.Application/NFMS.Application.csproj src/NFMS.Application/
COPY src/NFMS.Infrastructure/NFMS.Infrastructure.csproj src/NFMS.Infrastructure/
COPY src/NFMS.Web/NFMS.Web.csproj src/NFMS.Web/
RUN dotnet restore src/NFMS.Web/NFMS.Web.csproj
COPY src/ src/
RUN dotnet publish src/NFMS.Web/NFMS.Web.csproj -c Release -o /app /p:UseAppHost=false
RUN echo "---- Blazor script files ----" && find /app -name "blazor.web*" | head -20 && echo "---- static asset manifests ----" && ls /app | grep -i staticwebassets

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
RUN mkdir -p /keys /app/logs && chown -R $APP_UID /keys /app/logs
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "NFMS.Web.dll"]
