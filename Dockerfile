FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY src/BuildingBlocks/Msmo.Shared/Msmo.Shared.csproj src/BuildingBlocks/Msmo.Shared/
COPY src/Modules/Msmo.Modules.Identity/Msmo.Modules.Identity.csproj src/Modules/Msmo.Modules.Identity/
COPY src/Modules/Msmo.Modules.Doctors/Msmo.Modules.Doctors.csproj src/Modules/Msmo.Modules.Doctors/
COPY src/Modules/Msmo.Modules.Bookings/Msmo.Modules.Bookings.csproj src/Modules/Msmo.Modules.Bookings/
COPY src/Modules/Msmo.Modules.Chat/Msmo.Modules.Chat.csproj src/Modules/Msmo.Modules.Chat/
COPY src/Modules/Msmo.Modules.Dictionary/Msmo.Modules.Dictionary.csproj src/Modules/Msmo.Modules.Dictionary/
COPY src/Modules/Msmo.Modules.Translation/Msmo.Modules.Translation.csproj src/Modules/Msmo.Modules.Translation/
COPY src/Modules/Msmo.Modules.Notifications/Msmo.Modules.Notifications.csproj src/Modules/Msmo.Modules.Notifications/
COPY src/Msmo.Api/Msmo.Api.csproj src/Msmo.Api/

RUN dotnet restore src/Msmo.Api/Msmo.Api.csproj

COPY src/ src/
RUN dotnet publish src/Msmo.Api/Msmo.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
LABEL org.opencontainers.image.source="https://github.com/ahmed-Basal/msmo"
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Msmo.Api.dll"]
