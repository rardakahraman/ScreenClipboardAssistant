# ScreenClipboardAssistant v3.0.0 — Varlık-İlişki (ER) Diyagramı

Bu diyagram, `src/ScreenClipboardAssistant.Domain` ve `src/ScreenClipboardAssistant.Infrastructure` katmanlarındaki güncel EF Core Code-First entity ve ASP.NET Core Identity şemasını yansıtır.

```mermaid
erDiagram
    AspNetUsers ||--o{ AspNetUserRoles : "has roles"
    AspNetRoles ||--o{ AspNetUserRoles : "assigned to"
    AspNetUsers ||--o{ CaptureRecords : "owns (1:N)"
    CaptureRecords ||--o{ CaptureImages : "contains (1:N, Cascade)"
    AspNetUsers ||--o{ PromptTemplates : "owns personal (0..1:N)"

    AspNetUsers {
        string Id PK
        string Email UK
        string UserName UK
        string DisplayName "max 100"
        string PasswordHash
        datetimeoffset CreatedAt
    }

    AspNetRoles {
        string Id PK
        string Name UK "Admin | User"
    }

    AspNetUserRoles {
        string UserId PK, FK
        string RoleId PK, FK
    }

    CaptureRecords {
        guid Id PK
        string UserId FK "Indexed"
        string Title "max 200, Required"
        int SourceType "CaptureSourceType enum"
        string RedactedOcrText "max 32000, PrivacyGuard masked"
        string PromptUsed "max 4000"
        string AnalysisResult "Nullable"
        datetimeoffset CreatedAt "Indexed"
    }

    CaptureImages {
        guid Id PK
        guid CaptureRecordId FK "Cascade Delete"
        string FileName "max 255"
        string ContentType "max 100"
        long SizeBytes
        bytea ImageData "Max 10 MB"
    }

    PromptTemplates {
        guid Id PK
        string UserId FK "NULL = Global Template"
        string Title "max 120, Required"
        string PromptText "max 4000, Required"
        datetimeoffset CreatedAt
    }
```

## Şema ve Güvenlik Notları

- **Veri İzolasyonu:** Standart `User` rolündeki kullanıcılar yalnızca kendi `UserId` değerine ait `CaptureRecords` ve kişisel `PromptTemplates` kayıtlarını okuyabilir/silebilir.
- **Global vs. Kişisel Şablonlar:** `PromptTemplates.UserId == NULL` olan kayıtlar sistem geneli (Global) şablonlardır ve yalnızca `Admin` rolü tarafından yönetilir (`POST/DELETE /api/v1/admin/prompt-templates`).
- **Gizlilik Kalkanı:** `CaptureRecords.RedactedOcrText` ve `PromptUsed` alanları kaydedilmeden önce sunucu tarafındaki `PrivacyGuardService` tarafından maskelenir.
- **Çift Sağlayıcı Migration Desteği:** Yerel geliştirmede `Sqlite` (`Persistence/Migrations/`), bulutta `PostgreSql` (`Persistence/Migrations/PostgreSql/`) ayrı migration setleriyle yönetilir; `EnsureCreated()` kullanılmaz.
