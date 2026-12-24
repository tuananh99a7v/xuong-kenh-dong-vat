FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY XuongKenh.Api/XuongKenh.Api.csproj XuongKenh.Api/
RUN dotnet restore XuongKenh.Api/XuongKenh.Api.csproj
COPY XuongKenh.Api/ XuongKenh.Api/
RUN dotnet publish XuongKenh.Api/XuongKenh.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Npgsql dò thư viện này để hỗ trợ đăng nhập GSSAPI/Kerberos, ảnh gốc không có sẵn.
# ffmpeg: đọc, dựng và xem nhanh tệp trong kho.
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 ffmpeg && rm -rf /var/lib/apt/lists/*
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "XuongKenh.Api.dll"]
