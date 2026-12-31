FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY src/ScreenClipboardAssistant.Domain/ScreenClipboardAssistant.Domain.csproj src/ScreenClipboardAssistant.Domain/
COPY src/ScreenClipboardAssistant.Application/ScreenClipboardAssistant.Application.csproj src/ScreenClipboardAssistant.Application/
COPY src/ScreenClipboardAssistant.Infrastructure/ScreenClipboardAssistant.Infrastructure.csproj src/ScreenClipboardAssistant.Infrastructure/
COPY src/ScreenClipboardAssistant.Api/ScreenClipboardAssistant.Api.csproj src/ScreenClipboardAssistant.Api/

RUN dotnet restore src/ScreenClipboardAssistant.Api/ScreenClipboardAssistant.Api.csproj

COPY src/ScreenClipboardAssistant.Domain/ src/ScreenClipboardAssistant.Domain/
COPY src/ScreenClipboardAssistant.Application/ src/ScreenClipboardAssistant.Application/
COPY src/ScreenClipboardAssistant.Infrastructure/ src/ScreenClipboardAssistant.Infrastructure/
COPY src/ScreenClipboardAssistant.Api/ src/ScreenClipboardAssistant.Api/

RUN dotnet publish src/ScreenClipboardAssistant.Api/ScreenClipboardAssistant.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

RUN mkdir -p /app/data && chown -R app:app /app/data

COPY --from=build /app/publish .

USER app

ENV ASPNETCORE_URLS=http://+:8080
ENV Database__Provider=Sqlite
ENV ConnectionStrings__DefaultConnection="Data Source=/app/data/screenclipboard.db"

EXPOSE 8080

ENTRYPOINT ["dotnet", "ScreenClipboardAssistant.Api.dll"]
