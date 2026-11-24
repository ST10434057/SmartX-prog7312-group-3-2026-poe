# Security Notes

Part 1 includes defensive controls suitable for a simulated academic IoT gateway:

- strict validation of identifiers, locations, metric names, timestamps and numeric ranges;
- fixed-window API rate limiting;
- narrow CORS origins configured through `AllowedOrigins`;
- security headers on API responses;
- JSON depth limit plus a separate recursive tree depth guard;
- file-size cap and file-extension allow-list;
- `Path.GetFileName` and random server-side storage names to prevent path traversal;
- async file handling;
- encrypted attachment storage using AES-CBC with PKCS7 padding and HMAC-SHA256 authentication;
- constant-time MAC comparison before decryption;
- production encryption key supplied through `SMARTX_FILE_KEY_BASE64` rather than source control;
- Docker volume for persistent encrypted uploads.

## Production note

Authentication/authorisation is intentionally not invented because the Part 1 brief does not define user roles or an identity provider. Before exposing Smart-X on the public internet, add an identity layer such as Microsoft Entra ID, ASP.NET Core Identity or another lecturer-approved mechanism, terminate TLS at the host/reverse proxy, and place secrets in a managed secret store.
