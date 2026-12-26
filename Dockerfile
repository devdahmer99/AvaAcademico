FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["AvaAcademico.csproj", "./"]
RUN dotnet restore "AvaAcademico.csproj"

COPY . .
RUN dotnet publish "AvaAcademico.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

RUN mkdir -p /app/wwwroot/videos /app/wwwroot/uploads/avatares /app/wwwroot/uploads/livros /app/imports /home/app/.aspnet/DataProtection-Keys     && chown -R $APP_UID:$APP_UID /app/wwwroot/videos /app/wwwroot/uploads /app/imports /home/app/.aspnet/DataProtection-Keys

USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "AvaAcademico.dll"]
