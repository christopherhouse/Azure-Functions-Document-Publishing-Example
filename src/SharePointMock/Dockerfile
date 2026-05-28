FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Directory.Build.props", "./"]
COPY ["src/Shared/", "src/Shared/"]
COPY ["src/SharePointMock/", "src/SharePointMock/"]

RUN dotnet restore "src/SharePointMock/SharePointMock.csproj"
RUN dotnet publish "src/SharePointMock/SharePointMock.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENTRYPOINT ["dotnet", "SharePointMock.dll"]
