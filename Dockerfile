FROM node:24-alpine AS frontend
WORKDIR /workspace/client
COPY client/package*.json ./
RUN npm ci
COPY client/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/ParkSpot.Web/ParkSpot.Web.csproj src/ParkSpot.Web/
COPY tests/ParkSpot.Tests/ParkSpot.Tests.csproj tests/ParkSpot.Tests/
COPY ParkSpot.slnx ./
RUN dotnet restore ParkSpot.slnx
COPY Database/ Database/
COPY src/ src/
COPY tests/ tests/
RUN dotnet build ParkSpot.slnx -c Release --no-restore

FROM build AS tests
ENTRYPOINT ["dotnet", "test", "tests/ParkSpot.Tests", "-c", "Release", "--no-build", "--no-restore", "--logger", "console;verbosity=normal"]

FROM build AS publish
RUN dotnet publish src/ParkSpot.Web -c Release --no-build --no-restore -o /output

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=publish /output .
COPY --from=frontend /workspace/src/ParkSpot.Web/wwwroot/react ./wwwroot/react
RUN mkdir /keys && chown app:app /keys
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ParkSpot.Web.dll"]
