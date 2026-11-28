FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY TelegramSubscriptionBot.sln ./
COPY src/TelegramSubscriptionBot.Domain/TelegramSubscriptionBot.Domain.csproj src/TelegramSubscriptionBot.Domain/
COPY src/TelegramSubscriptionBot.Application/TelegramSubscriptionBot.Application.csproj src/TelegramSubscriptionBot.Application/
COPY src/TelegramSubscriptionBot.Infrastructure/TelegramSubscriptionBot.Infrastructure.csproj src/TelegramSubscriptionBot.Infrastructure/
COPY src/TelegramSubscriptionBot.Worker/TelegramSubscriptionBot.Worker.csproj src/TelegramSubscriptionBot.Worker/
RUN dotnet restore src/TelegramSubscriptionBot.Worker/TelegramSubscriptionBot.Worker.csproj
COPY . .
RUN dotnet publish src/TelegramSubscriptionBot.Worker/TelegramSubscriptionBot.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV DOTNET_EnableDiagnostics=0
ENTRYPOINT ["dotnet", "TelegramSubscriptionBot.Worker.dll"]
