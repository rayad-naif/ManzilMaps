# Manzil Maps — container image for the ASP.NET Core web app.
# Multi-stage: build with the .NET 8 SDK, run on the smaller ASP.NET 8 runtime.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
# Pin to net8.0 so the SDK-adaptive Directory.Build.props targets this runtime image.
RUN dotnet publish src/ManzilMaps.Web/ManzilMaps.Web.csproj -c Release -o /app -p:ManzilTfm=net8.0

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# Fallback bind; the app also honours $PORT at runtime (set by Render).
ENV ASPNETCORE_URLS=http://0.0.0.0:10000
EXPOSE 10000
ENTRYPOINT ["dotnet", "ManzilMaps.Web.dll"]
