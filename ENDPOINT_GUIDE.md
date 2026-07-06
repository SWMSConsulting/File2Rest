# Endpoint-Implementierungsanleitung für File2Rest

Diese Anleitung beschreibt, wie die Server-Endpunkte implementiert werden müssen, um mit der File2Rest-Konsolenanwendung zu kommunizieren.

---

## 1. Upload-Endpoint (POST)

Die Anwendung sendet neue Dateien per **POST** an den konfigurierten `--upload-endpoint`.

### Anfrage

| Eigenschaft | Wert |
|---|---|
| **Methode** | `POST` |
| **Content-Type** | `application/json` |
| **Authentifizierung** | Je nach `--auth-mode` (siehe unten) |

### Request-Body (JSON)

```json
{
  "fileName": "bericht.pdf",
  "filePath": "/watch/bericht.pdf",
  "fileSize": 245678,
  "base64Content": "JVBERi0xLjQKJcOkw7zDp...",
  "uploadedAt": "2026-07-06T11:30:00.000000+00:00",
  "userName": "marco",
  "hostName": "SERVER01",
  "sourceIdentifier": "warehouse-scan",
  "mimeType": "application/pdf",
  "extension": ".pdf"
}
```

### Verarbeitung auf dem Server

1. JSON-Body deserialisieren
2. `base64Content` in Byte-Array decodieren
3. Datei speichern oder weiterverarbeiten
4. Erfolgs-HTTP-Status zurückgeben (`200 OK` oder `201 Created`)

### Antwort

Ein beliebiger erfolgreicher HTTP-Status (2xx) reicht aus. Der Antwortbody wird vom Client nicht ausgewertet.

---

## 2. Download-Endpoint (GET)

Die Anwendung ruft regelmäßig per **GET** den konfigurierten `--download-endpoint` ab, um Dateien herunterzuladen.

### Anfrage

| Eigenschaft | Wert |
|---|---|
| **Methode** | `GET` |
| **Authentifizierung** | Je nach `--auth-mode` (siehe unten) |

### Antwort (JSON)

Der Server muss ein **JSON-Array** von Datei-Einträgen zurückgeben. Bei keine Dateien: leeres Array `[]`.

```json
[
  {
    "fileName": "export.xlsx",
    "base64Content": "UEsDBBQAAAAIAA...",
    "fileSize": 98765,
    "description": "Monatsexport Juli"
  },
  {
    "fileName": "logo.png",
    "base64Content": "iVBORw0KGgo...",
    "fileSize": 12345
  }
]
```

| Feld | Typ | Pflicht | Beschreibung |
|---|---|---|---|
| `fileName` | string | **Ja** | Dateiname mit Endung |
| `base64Content` | string | **Ja** | Base64-codierte Datei |
| `fileSize` | number | Nein | Dateigröße in Bytes |
| `description` | string | Nein | Optionale Beschreibung |

### Verhalten des Clients bei Antwort

- Jedes Array-Element wird als Datei in den `--import-folder` geschrieben
- Der Dateiname wird aus `fileName` genommen
- Bei gleichem Dateiname wird ein Zeitstempel angehängt
- Fehlt `fileName` oder `base64Content` → Eintrag wird übersprungen

---

## 3. Authentifizierung

Der Client unterstützt drei Authentifizierungsmodi. Der Server muss den jeweiligen Modus verarbeiten.

### 3.1 API-Key (`--auth-mode ApiKey`)

Der Client sendet den API-Key als HTTP-Header:

```
X-API-Key: my-secret-key
```

Der Header-Name ist über `--api-key-name` konfigurierbar (Standard: `X-API-Key`).

**Server-Seite (Beispiel):**
```csharp
// ASP.NET Core Middleware
var apiKey = Request.Headers["X-API-Key"].FirstOrDefault();
if (apiKey != "expected-key")
    return Forbid();
```

### 3.2 Custom Header (`--auth-mode Header`)

Der Client sendet einen benutzerdefinierten Header:

```
X-Custom-Token: my-token-value
```

Name und Wert werden über `--header-name` und `--header-value` konfiguriert.

**Server-Seite (Beispiel):**
```csharp
var token = Request.Headers["X-Custom-Token"].FirstOrDefault();
if (token != "expected-token")
    return Forbid();
```

### 3.3 Basic Auth (`--auth-mode Basic`)

Der Client sendet einen standardmäßigen `Authorization`-Header:

```
Authorization: Basic base64(username:password)
```

**Server-Seite (Beispiel):**
```csharp
// ASP.NET Core - in Program.cs
builder.Services.AddAuthentication(HttpAuthenticationSchemeNames.Basic)
    .AddBasic(options =>
    {
        options.Events.OnValidatePrincipal = context =>
        {
            if (context.Principal.Identity!.Name == "expected-user"
                && context.Options.Password == "expected-pass")
                return Task.CompletedTask;

            context.RejectPrincipal();
            return Task.CompletedTask;
        };
    });
```

---

## 4. Beispiel-Implementierung (ASP.NET Core Minimal API)

```csharp
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// --- Upload Endpoint ---
app.Post("/api/upload", async (HttpContext ctx) =>
{
    // API-Key prüfen
    var key = ctx.Request.Headers["X-API-Key"].FirstOrDefault();
    if (key != "my-secret-key")
        return Results.Unauthorized();

    using var reader = new StreamReader(ctx.Request.Body);
    var json = await reader.ReadToEndAsync();

    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    var payload = JsonSerializer.Deserialize<UploadPayload>(json, options);

    var fileBytes = Convert.FromBase64String(payload.Base64Content);
    await File.WriteAllBytesAsync($"uploads/{payload.FileName}", fileBytes);

    return Results.Ok(new { status = "uploaded", file = payload.FileName });
});

// --- Download Endpoint ---
app.MapGet("/api/files", async (HttpContext ctx) =>
{
    // API-Key prüfen
    var key = ctx.Request.Headers["X-API-Key"].FirstOrDefault();
    if (key != "my-secret-key")
        return Results.Unauthorized();

    var files = new List<FileEntry>();

    // Beispiel: Alle Dateien aus einem Ordner zurückgeben
    foreach (var path in Directory.GetFiles("exports"))
    {
        var bytes = await File.ReadAllBytesAsync(path);
        files.Add(new FileEntry
        {
            FileName = Path.GetFileName(path),
            Base64Content = Convert.ToBase64String(bytes),
            FileSize = bytes.Length
        });
    }

    return Results.Json(files);
});

app.Run();

// --- DTOs ---
public class UploadPayload
{
    public string FileName { get; set; }
    public string FilePath { get; set; }
    public long FileSize { get; set; }
    public string Base64Content { get; set; }
    public string UploadedAt { get; set; }
    public string UserName { get; set; }
    public string HostName { get; set; }
    public string SourceIdentifier { get; set; }
    public string MimeType { get; set; }
    public string Extension { get; set; }
}

public class FileEntry
{
    public string FileName { get; set; }
    public string Base64Content { get; set; }
    public long FileSize { get; set; }
    public string Description { get; set; }
}
```

---

## 5. Schnellstart-Checkliste für den Server

- [ ] POST-Endpoint erstellt und getestet
- [ ] GET-Endpoint erstellt und getestet
- [ ] Authentifizierung implementiert (API-Key / Header / Basic)
- [ ] Base64-Decodierung auf Server-Seite funktioniert
- [ ] JSON-Felder sind case-insensitive (Client sendet camelCase)
- [ ] CORS konfiguriert (falls erforderlich)
- [ ] TLS/HTTPS eingerichtet (oder `--skip-tls-verify` am Client)
- [ ] Fehlerfälle getestet (ungültige Auth, fehlende Felder, etc.)