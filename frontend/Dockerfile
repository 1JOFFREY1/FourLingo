FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .
RUN dotnet publish FourLingo.Web/FourLingo.Web.csproj \
    --configuration Release \
    --output /app/publish \
    /p:UseAppHost=false

FROM nginx:alpine AS final

COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
# .NET 10 publishes Blazor static assets under wwwroot/.
COPY --from=build /app/publish/wwwroot /usr/share/nginx/html

# Overridden per environment (compose uses http://api:8080, the platform uses
# its private service DNS name).
ENV API_UPSTREAM=http://api:8080
ENV PORT=8080
EXPOSE 8080
