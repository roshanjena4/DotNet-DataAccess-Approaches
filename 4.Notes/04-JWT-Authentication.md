# 4. JWT Authentication

**Authentication:** who are you? Failure = **401**.
**Authorization:** are you allowed? Failure = **403**.

## What is a JWT?
Three Base64Url parts separated by dots:
```text
 eyJhbGciOi... . eyJzdWIiOi... . 3v9Xk...
 HEADER          PAYLOAD         SIGNATURE
 algorithm       claims          HMAC-SHA256(header + "." + payload, secret key)
```
Our payload: `sub` (user id), `email`, `role`, `jti` (token id), `iss`, `aud`, `exp`.

> The payload is **readable by anyone**. It is signed, not encrypted. Never put a password or private data in it. The signature only proves that nobody changed it.

## The flow
```text
 Client                                API                               Database
   | POST /login (email, password)      |                                    |
   |----------------------------------->| read the user, verify the hash --->|
   |                                    | save SHA-256(refresh token) ------>|
   |<-- access token (15 min) ----------|                                    |
   |    refresh token (7 days)          |                                    |
   |                                    |                                    |
   | GET /employees + Bearer token      |                                    |
   |----------------------------------->| check signature, issuer, audience, |
   |<-- 200 ----------------------------| expiry (NO database call)          |
   |                                    |                                    |
   | ... 15 minutes later: 401 ...      |                                    |
   | POST /refresh (refresh token)      |                                    |
   |----------------------------------->| revoke the old, save the new ----->|
   |<-- new access + refresh token -----|                                    |
```

## Step by step: what we did
1. **Options:** [JwtOptions.cs](../1.EfCoreDbFirst/Auth/JwtOptions.cs). `ValidateOnStart` stops the app at startup when the key is missing or shorter than 32 characters.
2. **Create tokens:** [TokenService.cs](../1.EfCoreDbFirst/Auth/TokenService.cs).
3. **Validate tokens:** [AuthSetup.cs](../1.EfCoreDbFirst/Auth/AuthSetup.cs) checks issuer, audience, signature, algorithm and lifetime.
4. **Login logic:** [AuthService.cs](../1.EfCoreDbFirst/Auth/AuthService.cs).
5. **Pipeline:** `UseAuthentication()` must come before `UseAuthorization()`.
6. **Protect endpoints:** `[Authorize]` on the controller, `[Authorize(Roles = "Admin")]` on writes.

## Security decisions, and why

| Decision | Reason |
|---|---|
| Passwords use `PasswordHasher` (PBKDF2, salt, many rounds) | It is slow on purpose, so guessing is expensive. Never use plain SHA-256 for passwords. |
| Refresh tokens are stored as SHA-256 | They are already 512 random bits, so a fast hash is enough. A stolen database gives no usable token. |
| The access token lives 15 minutes | It cannot easily be cancelled, so keep it short |
| Each refresh token works **once** (rotation) | If an old one is used again it may be stolen, so **all** of that user's refresh tokens are revoked |
| Login gives the same message for a wrong email and a wrong password | does not confirm which accounts exist |
| Registration ignores roles | otherwise anyone could become Admin |
| `ClockSkew` is 30 seconds | the default of 5 minutes would extend every token |

## Before production
- Put the key in an environment variable (`Jwt__Key`) or a secret vault. Locally prefer `dotnet user-secrets`.
- Use HTTPS only. Add rate limiting and account lockout to login.
- If several services validate tokens, sign with RS256: a private key signs, and the public key validates.
- Consider ASP.NET Core Identity, Microsoft Entra ID or another identity provider instead of your own user table.
- In browsers, keep the refresh token in an `HttpOnly`, `Secure`, `SameSite` cookie. Values in `localStorage` can be stolen through XSS.

**"How do I log out with JWT?"** Revoke the refresh token. The access token still works until it expires. For instant logout, keep a deny-list of `jti` values in Redis, at the cost of one lookup per request.
