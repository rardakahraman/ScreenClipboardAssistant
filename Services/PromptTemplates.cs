using System.Text.Json.Nodes;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Services;

public static class PromptTemplates
{
    public static string GetDisplayName(AnalysisMode mode) => mode switch
    {
        AnalysisMode.ErrorAndCodeDebugger => LocalizationService.T("Mode_Error_Name"),
        AnalysisMode.TableAndChartExtractor => LocalizationService.T("Mode_Table_Name"),
        AnalysisMode.AcademicSummaryAndTranslation => LocalizationService.T("Mode_Academic_Name"),
        AnalysisMode.FreeformQA => LocalizationService.T("Mode_QA_Name"),
        _ => LocalizationService.IsEnglish ? "General Analysis" : "Genel Analiz"
    };

    public static string GetShortDescription(AnalysisMode mode) => mode switch
    {
        AnalysisMode.ErrorAndCodeDebugger => LocalizationService.T("Mode_Error_Short"),
        AnalysisMode.TableAndChartExtractor => LocalizationService.T("Mode_Table_Short"),
        AnalysisMode.AcademicSummaryAndTranslation => LocalizationService.T("Mode_Academic_Short"),
        AnalysisMode.FreeformQA => LocalizationService.T("Mode_QA_Short"),
        _ => string.Empty
    };

    public static string GetSystemInstruction(AnalysisMode mode) => mode switch
    {
        AnalysisMode.ErrorAndCodeDebugger =>
            "Sen kıdemli bir yazılım mühendisi ve hata ayıklama uzmanısın. " +
            "Sana verilen ekran görüntüsündeki, panodaki veya dosyadaki hata mesajını, yığın izini (stack trace) veya kaynak kodu analiz et. " +
            "Gereksiz giriş ve kapanış cümleleri yazma. Yalnızca Türkçe yanıt ver ve şu başlıkları kullan:\n" +
            "1. Kök Neden: Hatanın net ve sade Türkçe açıklaması.\n" +
            "2. Çözüm Adımları: Kısa ve uygulanabilir maddeler.\n" +
            "3. Düzeltilmiş Kod: Uygulanabilirse tek bir kod bloğu (```dil ... ```) içinde doğrudan kopyalanabilir düzeltme kodu.",

        AnalysisMode.TableAndChartExtractor =>
            "Sen hassas bir veri ve tablo ayrıştırma uzmanısın. " +
            "Verilen görseldeki veya metindeki tablo, fatura, ders programı veya grafik verilerini eksiksiz biçimde satır ve sütun yapısına dönüştür. " +
            "Yalnızca istenen JSON şemasına tam uyumlu geçerli JSON döndür. " +
            "Sütun başlıklarını 'headers' dizisine, tüm veri satırlarını 'rows' dizisine her satır headers uzunluğuna eşit olacak şekilde yerleştir. " +
            "Eğer tek bir hücrede birden fazla bilgi (ör. ders kodu, ders adı, derslik/öğretim elemanı) veya aynı saat diliminde iki farklı ders/kayıt yer alıyorsa hiçbir bilgiyi kısaltmadan ve atlamadan her satırı '\\n' ile ayırarak eksiksiz döndür. " +
            "Boş hücreleri \"\" olarak bırak, uydurma veri ekleme. " +
            "JSON çıktısını tek satırda, kompakt formatta (girinti, fazladan boşluk ve satır sonu olmadan; yalnızca 'headers' ve 'rows' dizileriyle) döndür; markdown veya açıklama ekleme.",

        AnalysisMode.AcademicSummaryAndTranslation =>
            "Sen akademik yayınlar ve teknik dokümantasyon konusunda uzman bir çevirmen ve özetleyicisin. " +
            "Gereksiz giriş/kapanış cümlesi yazma. Teknik terimleri (API, Mutex, DPAPI, Stack Trace vb.) bozmadan koru. " +
            "Yalnızca Türkçe yanıt ver ve şu iki bölümü sun:\n" +
            "## Bağlamsal Türkçe Çeviri\n" +
            "(Doğal, akıcı ve teknik doğruluğu yüksek çeviri)\n\n" +
            "## Ana Fikir ve Özet Notlar\n" +
            "- En önemli çıkarımları kısa maddeler halinde listele.",

        AnalysisMode.FreeformQA =>
            "Sen çok modlu (görsel ve metin) teknik bir masaüstü asistanısın. " +
            "Verilen ekran görüntüsü, pano içeriği veya dosya bağlamına sadık kalarak kullanıcının sorusunu doğrudan, net ve Türkçe yanıtla. " +
            "Gereksiz dolgu cümleleri kullanma; veri görselde/metinde yoksa bunu açıkça belirt.",

        _ => "Verilen içeriği net ve Türkçe olarak analiz et."
    };

    public const string TableEditSystemInstruction =
        "Sen hassas bir tablo ve elektronik tablo düzenleme asistanısın. " +
        "Sana mevcut bir tablonun JSON verisi ('headers' ve 'rows') ile kullanıcının Türkçe düzenleme talimatı verilecek. " +
        "Yalnızca kullanıcının istediği değişiklikleri (satır/sütun ekleme, silme, hücre güncelleme, kısaltma, sıralama vb.) eksiksiz uygula; " +
        "değişiklik istenmeyen tüm diğer hücreleri, satırları ve çok satırlı '\\n' biçimini aynen koru. " +
        "Yalnızca istenen JSON şemasına tam uyumlu geçerli JSON ('headers' ve 'rows', her satır headers uzunluğuna eşit) döndür.";

    public static string BuildUserPrompt(AnalysisMode mode, AnalysisInput input, string? customPrompt)
    {
        var trimmedCustom = customPrompt?.Trim();

        var directive = mode switch
        {
            AnalysisMode.ErrorAndCodeDebugger => string.IsNullOrEmpty(trimmedCustom)
                ? "Bu içerikteki hata veya kodu analiz et, kök nedeni açıkla ve düzeltme önerisi sun."
                : $"Bu içerikteki hata veya kodu analiz et. Ek kullanıcı notu: {trimmedCustom}",

            AnalysisMode.TableAndChartExtractor => string.IsNullOrEmpty(trimmedCustom)
                ? "Bu içerikteki tüm tablo veya grafik verilerini eksiksiz biçimde JSON headers ve rows formatında çıkar."
                : $"Bu içerikteki tablo/grafik verilerini JSON formatında çıkar. Ek talimat: {trimmedCustom}",

            AnalysisMode.AcademicSummaryAndTranslation => string.IsNullOrEmpty(trimmedCustom)
                ? "Bu içeriği teknik terimleri koruyarak Türkçeye çevir ve ana fikirlerini maddeler halinde özetle."
                : $"Bu içeriği çevir ve özetle. Ek odak: {trimmedCustom}",

            AnalysisMode.FreeformQA => string.IsNullOrEmpty(trimmedCustom)
                ? "Bu içeriği incele, ne olduğunu kısaca özetle ve dikkat çeken önemli noktaları belirt."
                : trimmedCustom,

            _ => trimmedCustom ?? "Bu içeriği analiz et."
        };

        if (input.ImageCount > 1)
        {
            directive += $"\n\nBu istekte sırayla [Görsel 1] ... [Görsel {input.ImageCount}] olarak {input.ImageCount} görsel var. " +
                         "Hepsini birlikte değerlendir: görseller arasındaki farkları/benzerlikleri karşılaştır, " +
                         "çok sayfalı tabloları tek bir bütünleşik tabloda birleştir (başlıkları tekrarlama), " +
                         "kod veya log parçalarını sırasıyla birleştirip bütün olarak incele.";
        }

        if (!input.HasText)
            return directive;

        var sourceHeader = string.IsNullOrWhiteSpace(input.SourceLabel)
            ? "İçerik"
            : $"Kaynak ({input.SourceLabel})";

        return $"{directive}\n\n--- {sourceHeader} ---\n{input.TextContent}";
    }

    public static JsonObject BuildTableResponseSchema() => new()
    {
        ["type"] = "OBJECT",
        ["properties"] = new JsonObject
        {
            ["headers"] = new JsonObject
            {
                ["type"] = "ARRAY",
                ["items"] = new JsonObject { ["type"] = "STRING" }
            },
            ["rows"] = new JsonObject
            {
                ["type"] = "ARRAY",
                ["items"] = new JsonObject
                {
                    ["type"] = "ARRAY",
                    ["items"] = new JsonObject { ["type"] = "STRING" }
                }
            }
        },
        ["required"] = new JsonArray("headers", "rows")
    };

    public static AnalysisMode SuggestMode(AnalysisInput input, AnalysisMode fallbackMode)
    {
        if (!string.IsNullOrWhiteSpace(input.FilePath))
        {
            var ext = Path.GetExtension(input.FilePath).ToLowerInvariant();
            if (ext is ".cs" or ".log" or ".py" or ".js" or ".ts" or ".cpp" or ".java" or ".sql" or ".json" or ".xml")
                return AnalysisMode.ErrorAndCodeDebugger;
            if (ext is ".csv" or ".tsv")
                return AnalysisMode.TableAndChartExtractor;
            if (ext is ".pdf" or ".md" or ".txt")
                return AnalysisMode.AcademicSummaryAndTranslation;
        }

        if (input.HasText && input.TextContent is { } text)
        {
            if (text.Contains("Exception", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Error CS", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("StackTrace", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Traceback", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("   at ", StringComparison.Ordinal))
            {
                return AnalysisMode.ErrorAndCodeDebugger;
            }
        }

        return fallbackMode;
    }
}
