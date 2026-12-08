using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using QuizApp.Api.Data;
using QuizApp.Api.Models;

namespace QuizApp.Api.Services;

/// <summary>
/// Modul Pembentukan Avatar (Modular SVG Avatar Builder 6 Layer + 12 Preset Cepat + Item Unlockable)
/// serta generator Friend Code & pemetaan Divisi Elo Duel Otak.
/// </summary>
public static class AvatarBuilderService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public sealed record LayerOption(string Id, string Label, string Value, bool LockedByDefault = false, string? UnlockRule = null);
    public sealed record AvatarPreset(string Id, string Name, string Theme, AvatarConfig Config);

    public static readonly LayerOption[] Skins =
    {
        new("porcelain", "Cerah Alami", "#FDE2C8"),
        new("warm_light", "Kuning Langsat", "#F5CBA7"),
        new("golden", "Sawo Cerah", "#E5B285"),
        new("tan", "Sawo Matang", "#C68B59"),
        new("caramel", "Karamel Hangat", "#A66A3E"),
        new("chestnut", "Cokelat Tua", "#7E4B2A"),
        new("espresso", "Eksotis Gelap", "#56321B"),
        new("mint_bot", "Bot Mint", "#A7F3D0")
    };

    public static readonly LayerOption[] Hairs =
    {
        new("short", "Pendek Rapi", "short"),
        new("spiky", "Spiky Dinamis", "spiky"),
        new("curly", "Ikal Keriting", "curly"),
        new("wavy", "Bergelombang", "wavy"),
        new("bob", "Bob Klasik", "bob"),
        new("ponytail", "Kuncir Kuda", "ponytail"),
        new("hijab_classic", "Hijab Klasik", "hijab_classic"),
        new("hijab_modern", "Hijab Modern", "hijab_modern"),
        new("bun", "Sanggul Modern", "bun"),
        new("afro", "Afro Bervolume", "afro"),
        new("cap", "Topi Kasual", "cap"),
        new("beanie", "Kupluk Hangat", "beanie"),
        new("scientist", "Rambut Ilmuwan", "scientist"),
        new("bald", "Plontos Keren", "bald")
    };

    public static readonly LayerOption[] HairColors =
    {
        new("#1E293B", "Hitam Arang", "#1E293B"),
        new("#451A03", "Cokelat Espresso", "#451A03"),
        new("#92400E", "Cokelat Kastanye", "#92400E"),
        new("#D97706", "Pirang Madu", "#D97706"),
        new("#DC2626", "Merah Rubi", "#DC2626"),
        new("#2563EB", "Biru Elektrik", "#2563EB"),
        new("#7C3AED", "Ungu Galaksi", "#7C3AED"),
        new("#0D9488", "Teal Samudra", "#0D9488"),
        new("#EC4899", "Pink Pastel", "#EC4899"),
        new("#E2E8F0", "Perak Platinum", "#E2E8F0")
    };

    public static readonly LayerOption[] Eyes =
    {
        new("normal", "Cerah Normal", "normal"),
        new("happy", "Ceria Tersenyum", "happy"),
        new("wink", "Kedip Pintar", "wink"),
        new("focused", "Fokus Strategis", "focused"),
        new("sparkle", "Berbinar", "sparkle"),
        new("sleepy", "Santai Kalem", "sleepy"),
        new("cool", "Percaya Diri", "cool"),
        new("determined", "Pantang Menyerah", "determined")
    };

    public static readonly LayerOption[] Mouths =
    {
        new("smile", "Senyum Hangat", "smile"),
        new("grin", "Tawa Lebar", "grin"),
        new("laugh", "Gembira", "laugh"),
        new("calm", "Kalem Elegan", "calm"),
        new("surprised", "Terkejut", "surprised"),
        new("smirk", "Senyum Taktis", "smirk"),
        new("whistle", "Bersiul Santai", "whistle"),
        new("cat", "Imut (:3)", "cat")
    };

    public static readonly LayerOption[] Accessories =
    {
        new("none", "Tanpa Aksesoris", "none"),
        new("glasses", "Kacamata Cerdas", "glasses"),
        new("sunglasses", "Kacamata Hitam", "sunglasses"),
        new("headphones", "Headphone Audio", "headphones"),
        new("ribbon", "Pita Ceria", "ribbon"),
        new("mustache", "Kumis Klasik", "mustache"),
        new("crown", "Mahkota Juara", "crown", true, "Terbuka di Elo >= 1200 (Gold), Advance/Expert Pro, atau Juara Musiman"),
        new("cyber_visor", "Visor Futuristik", "cyber_visor", true, "Terbuka di Duel Level >= 3 atau Win Streak >= 3")
    };

    public static readonly LayerOption[] Outfits =
    {
        new("casual_blue", "Kaus Biru Cerdas", "#2563EB"),
        new("blazer_navy", "Blazer Profesional", "#1E3A8A"),
        new("hoodie_purple", "Hoodie Taktis", "#7C3AED"),
        new("lab_coat", "Jas Lab Ilmuwan", "#F8FAFC"),
        new("sweater_emerald", "Sweter Zamrud", "#059669"),
        new("jacket_orange", "Jaket Petualang", "#EA580C"),
        new("batik_gold", "Batik Nusantara", "#B45309"),
        new("sport_red", "Jersey Juara", "#DC2626"),
        new("turtleneck_dark", "Turtleneck Modern", "#334155"),
        new("cardigan_pink", "Kardigan Kreatif", "#DB2777")
    };

    public static readonly LayerOption[] BgColors =
    {
        new("#DBEAFE", "Langit Cerah", "#DBEAFE"),
        new("#DCFCE7", "Mint Segar", "#DCFCE7"),
        new("#FEF3C7", "Mentari Hangat", "#FEF3C7"),
        new("#F3E8FF", "Lavender", "#F3E8FF"),
        new("#FFE4E6", "Mawar Lembut", "#FFE4E6"),
        new("#CFFAFE", "Sian Tropis", "#CFFAFE"),
        new("#E0E7FF", "Indigo Muda", "#E0E7FF"),
        new("#FFEDD5", "Persik Cerah", "#FFEDD5"),
        new("#F1F5F9", "Abu Minimalis", "#F1F5F9"),
        new("#FEF9C3", "Kuning Cerdas", "#FEF9C3")
    };

    public static readonly LayerOption[] Frames =
    {
        new("default", "Bingkai Polos", "#CBD5E1"),
        new("bronze", "Bingkai Bronze", "#CD7F32"),
        new("silver", "Bingkai Silver", "#94A3B8", true, "Terbuka di Elo >= 1000 (Divisi Silver)"),
        new("gold", "Bingkai Gold", "#F59E0B", true, "Terbuka di Elo >= 1200 (Divisi Gold) atau Advance Pro"),
        new("diamond", "Bingkai Diamond", "#38BDF8", true, "Terbuka di Elo >= 1600 (Divisi Diamond) atau Expert Pro"),
        new("grandmaster", "Bingkai Grandmaster", "#A855F7", true, "Terbuka di Elo >= 1800 (Grandmaster) atau Juara Musiman Hall of Fame")
    };

    public static readonly AvatarPreset[] Presets =
    {
        new("av_01", "Cendekia Muda", "Ilmuwan", new("warm_light", "short", "#1E293B", "focused", "smile", "glasses", "blazer_navy", "#DBEAFE", "silver")),
        new("av_02", "Hijab Inovator", "Teknologi", new("warm_light", "hijab_modern", "#2563EB", "sparkle", "smile", "glasses", "casual_blue", "#CFFAFE", "silver")),
        new("av_03", "Profesor Sains", "Sains", new("porcelain", "scientist", "#E2E8F0", "happy", "grin", "glasses", "lab_coat", "#DCFCE7", "silver")),
        new("av_04", "Ahli Strategi", "Taktis", new("tan", "spiky", "#1E293B", "determined", "smirk", "headphones", "hoodie_purple", "#F3E8FF", "silver")),
        new("av_05", "Penjelajah Dunia", "Geografi", new("golden", "cap", "#92400E", "cool", "grin", "sunglasses", "jacket_orange", "#FEF3C7", "silver")),
        new("av_06", "Duta Nusantara", "Budaya", new("tan", "hijab_classic", "#B45309", "happy", "smile", "none", "batik_gold", "#FFEDD5", "silver")),
        new("av_07", "Detektif Logika", "Penalaran", new("porcelain", "wavy", "#451A03", "focused", "calm", "glasses", "turtleneck_dark", "#F1F5F9", "silver")),
        new("av_08", "Kreator Ceria", "Kreatif", new("warm_light", "bob", "#EC4899", "wink", "laugh", "ribbon", "cardigan_pink", "#FFE4E6", "silver")),
        new("av_09", "Atlet Cerdas", "Kompetitif", new("caramel", "curly", "#1E293B", "determined", "grin", "none", "sport_red", "#FEF9C3", "silver")),
        new("av_10", "Musisi Santai", "Seni", new("golden", "beanie", "#0D9488", "sleepy", "whistle", "headphones", "sweater_emerald", "#DCFCE7", "silver")),
        new("av_11", "Maestro Klasik", "Sejarah", new("chestnut", "bald", "#1E293B", "cool", "smile", "mustache", "blazer_navy", "#E0E7FF", "silver")),
        new("av_12", "Robo Quiz", "AI & Robotik", new("mint_bot", "afro", "#7C3AED", "sparkle", "cat", "headphones", "hoodie_purple", "#E0E7FF", "silver"))
    };

    private static readonly HashSet<string> ValidSkins = new(Skins.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidHairs = new(Hairs.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidHairColors = new(HairColors.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidEyes = new(Eyes.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidMouths = new(Mouths.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidAccessories = new(Accessories.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidOutfits = new(Outfits.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidBgColors = new(BgColors.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidFrames = new(Frames.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);

    public static string GetDivision(int rating) => rating switch
    {
        >= 1800 => "Grandmaster",
        >= 1600 => "Diamond",
        >= 1400 => "Platinum",
        >= 1200 => "Gold",
        >= 1000 => "Silver",
        _ => "Bronze"
    };

    public static AvatarConfig GetPresetConfig(string? presetId)
    {
        var found = Presets.FirstOrDefault(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
        return found?.Config ?? Presets[0].Config;
    }

    public static AvatarConfig ParseOrDefault(string? avatarId, string? configJson)
    {
        if (!string.IsNullOrWhiteSpace(configJson))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<AvatarConfig>(configJson, JsonOpts);
                if (parsed != null) return parsed;
            }
            catch { /* fallback to preset */ }
        }
        return GetPresetConfig(avatarId);
    }

    public static string SerializeConfig(AvatarConfig cfg) => JsonSerializer.Serialize(cfg, JsonOpts);

    public static (HashSet<string> UnlockedAccessories, HashSet<string> UnlockedFrames) ComputeUnlocks(
        Dictionary<string, object?> userRow,
        HashSet<string> achievements)
    {
        var rating = Math.Max(userRow.I("duel_rating"), userRow.I("peak_duel_rating"));
        if (rating <= 0) rating = 1000;
        var level = Math.Max(1, userRow.I("duel_level"));
        var bestStreak = Math.Max(userRow.I("duel_streak"), userRow.I("duel_best_streak"));
        var proTier = userRow.S("pro_tier");
        var isAdvance = string.Equals(proTier, ProTierService.TierAdvance, StringComparison.OrdinalIgnoreCase);
        var isExpert = string.Equals(proTier, ProTierService.TierExpert, StringComparison.OrdinalIgnoreCase);
        var isSeasonChamp = achievements.Contains("SEASON_CHAMPION");

        var acc = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "none", "glasses", "sunglasses", "headphones", "ribbon", "mustache"
        };
        if (rating >= 1200 || isAdvance || isExpert || isSeasonChamp)
            acc.Add("crown");
        if (level >= 3 || bestStreak >= 3 || achievements.Contains("UNSTOPPABLE_3"))
            acc.Add("cyber_visor");

        var frames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "default", "bronze"
        };
        if (rating >= 1000) frames.Add("silver");
        if (rating >= 1200 || isAdvance || isExpert) frames.Add("gold");
        if (rating >= 1600 || isExpert) frames.Add("diamond");
        if (rating >= 1800 || isSeasonChamp) frames.Add("grandmaster");

        return (acc, frames);
    }

    public static (string AvatarId, AvatarConfig Config, string? Error, bool IsLockedError) ValidateAndNormalize(
        AvatarUpdateRequest req,
        HashSet<string> unlockedAccessories,
        HashSet<string> unlockedFrames)
    {
        AvatarConfig raw;
        string avatarId;

        if (!string.IsNullOrWhiteSpace(req.PresetId) && req.Config == null)
        {
            var preset = Presets.FirstOrDefault(p => string.Equals(p.Id, req.PresetId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (preset == null)
                return ("av_01", Presets[0].Config, $"Preset avatar '{req.PresetId}' tidak ditemukan.", false);
            avatarId = preset.Id;
            raw = preset.Config;
            if (!unlockedFrames.Contains(raw.Frame))
                raw = raw with { Frame = "bronze" };
            return (avatarId, raw, null, false);
        }

        if (req.Config == null)
            return ("av_01", Presets[0].Config, "Pilih preset avatar atau kirim konfigurasi avatar modular.", false);

        raw = req.Config;
        avatarId = string.IsNullOrWhiteSpace(req.PresetId) ? "custom" : req.PresetId.Trim();

        if (!ValidSkins.Contains(raw.Skin)) return (avatarId, raw, "Pilihan warna kulit tidak valid.", false);
        if (!ValidHairs.Contains(raw.Hair)) return (avatarId, raw, "Pilihan gaya rambut/hijab tidak valid.", false);
        if (!ValidHairColors.Contains(raw.HairColor)) return (avatarId, raw, "Pilihan warna rambut tidak valid.", false);
        if (!ValidEyes.Contains(raw.Eyes)) return (avatarId, raw, "Pilihan mata tidak valid.", false);
        if (!ValidMouths.Contains(raw.Mouth)) return (avatarId, raw, "Pilihan mulut tidak valid.", false);
        if (!ValidAccessories.Contains(raw.Accessory)) return (avatarId, raw, "Pilihan aksesoris tidak valid.", false);
        if (!ValidOutfits.Contains(raw.Outfit)) return (avatarId, raw, "Pilihan pakaian tidak valid.", false);
        if (!ValidBgColors.Contains(raw.BgColor)) return (avatarId, raw, "Pilihan warna latar belakang tidak valid.", false);
        if (!ValidFrames.Contains(raw.Frame)) return (avatarId, raw, "Pilihan bingkai tidak valid.", false);

        if (!unlockedAccessories.Contains(raw.Accessory))
            return (avatarId, raw, $"Aksesoris '{raw.Accessory}' masih terkunci. Capai syarat prestasi terlebih dahulu!", true);

        if (!unlockedFrames.Contains(raw.Frame))
            return (avatarId, raw, $"Bingkai '{raw.Frame}' masih terkunci. Naikkan Elo Rating atau Pro Tier terlebih dahulu!", true);

        return (avatarId, raw, null, false);
    }

    public static string GenerateUniqueFriendCode(DbConnection conn)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        for (var attempt = 0; attempt < 30; attempt++)
        {
            var chars = new char[6];
            for (var i = 0; i < chars.Length; i++)
                chars[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];

            var code = "QP-" + new string(chars);
            var exists = conn.Scalar<long>("SELECT COUNT(1) FROM users WHERE friend_code=@code", new { code });
            if (exists == 0) return code;
        }
        return "QP-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }
}
