# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 5000

# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Musync.Api/Musync.Api.csproj", "Musync.Api/"]
COPY ["Musync.Application/Musync.Application.csproj", "Musync.Application/"]
COPY ["Musync.Domain/Musync.Domain.csproj", "Musync.Domain/"]
COPY ["Musync.Persistance/Musync.Persistance.csproj", "Musync.Persistance/"]
RUN dotnet restore "./Musync.Api/Musync.Api.csproj"
COPY . .
WORKDIR "/src/Musync.Api"
RUN dotnet build "./Musync.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Musync.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
# The app runs as the non-root $APP_UID, so it must own the folders it writes to: the
# SQLite database and the upload folders. docker-compose mounts named volumes on these,
# and a new named volume takes its ownership (and default.jpg) from the image.
USER root
RUN mkdir -p /app/data /app/wwwroot/images /app/wwwroot/profile-pictures /app/wwwroot/band-pictures /app/wwwroot/release-covers \
    && chown -R $APP_UID /app/data /app/wwwroot/images /app/wwwroot/profile-pictures /app/wwwroot/band-pictures /app/wwwroot/release-covers
USER $APP_UID
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://0.0.0.0:5000
ENTRYPOINT ["dotnet", "Musync.Api.dll"]