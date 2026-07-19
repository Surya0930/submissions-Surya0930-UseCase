FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["FlightStatus.Api/FlightStatus.Api.csproj", "FlightStatus.Api/"]
RUN dotnet restore "FlightStatus.Api/FlightStatus.Api.csproj"
COPY . .
WORKDIR "/src/FlightStatus.Api"
RUN dotnet publish "FlightStatus.Api.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "FlightStatus.Api.dll"]
