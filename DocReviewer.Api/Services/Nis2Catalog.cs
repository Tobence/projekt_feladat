using DocReviewer.Api.Models;

namespace DocReviewer.Api.Services;

public static class Nis2Catalog
{
    public static List<Nis2Control> GetDefaultControls()
    {
        return new List<Nis2Control>
        {
            new Nis2Control
            {
                Code = "NIS2-21-2-A",
                Title = "Kockázatelemzés és információbiztonsági politikák",
                Description = "A szervezet rendelkezik-e kockázatelemzési módszertannal és információbiztonsági politikákkal?",
                ArticleReference = "Article 21(2)(a)"
            },
            new Nis2Control
            {
                Code = "NIS2-21-2-B",
                Title = "Incidenskezelés",
                Description = "Van-e dokumentált incidenskezelési folyamat, felelősök, eszkalációs út és jelentési eljárás?",
                ArticleReference = "Article 21(2)(b)"
            },
            new Nis2Control
            {
                Code = "NIS2-21-2-C",
                Title = "Üzletfolytonosság, mentés és katasztrófavédelem",
                Description = "Rendelkezik-e a szervezet üzletfolytonossági, mentési, katasztrófavédelmi és kríziskezelési intézkedésekkel?",
                ArticleReference = "Article 21(2)(c)"
            },
            new Nis2Control
            {
                Code = "NIS2-21-2-D",
                Title = "Ellátási lánc biztonsága",
                Description = "Kezeli-e a közvetlen szállítók és szolgáltatók biztonsági kockázatait, követelményeit és felügyeletét?",
                ArticleReference = "Article 21(2)(d)"
            },
            new Nis2Control
            {
                Code = "NIS2-21-2-E",
                Title = "Rendszerfejlesztés, karbantartás és sebezhetőségkezelés",
                Description = "Van-e biztonságos beszerzési, fejlesztési, karbantartási és sebezhetőségkezelési gyakorlat?",
                ArticleReference = "Article 21(2)(e)"
            },
            new Nis2Control
            {
                Code = "NIS2-21-2-F",
                Title = "Hatékonyságértékelés",
                Description = "Méri-e és értékeli-e a szervezet a kiberbiztonsági intézkedések hatékonyságát?",
                ArticleReference = "Article 21(2)(f)"
            },
            new Nis2Control
            {
                Code = "NIS2-21-2-G",
                Title = "Kiberhigiénia és képzés",
                Description = "Van-e alapvető kiberhigiéniai gyakorlat és rendszeres kiberbiztonsági képzés?",
                ArticleReference = "Article 21(2)(g)"
            },
            new Nis2Control
            {
                Code = "NIS2-21-2-H",
                Title = "Kriptográfia és titkosítás",
                Description = "Rendelkezik-e a szervezet kriptográfiai és titkosítási politikával, valamint releváns eljárásokkal?",
                ArticleReference = "Article 21(2)(h)"
            },
            new Nis2Control
            {
                Code = "NIS2-21-2-I",
                Title = "HR-biztonság, hozzáférés-vezérlés és eszközkezelés",
                Description = "Van-e HR-biztonsági, hozzáférés-vezérlési és eszközkezelési politika?",
                ArticleReference = "Article 21(2)(i)"
            },
            new Nis2Control
            {
                Code = "NIS2-21-2-J",
                Title = "Többfaktoros hitelesítés és biztonságos kommunikáció",
                Description = "Alkalmaz-e a szervezet többfaktoros hitelesítést, valamint biztonságos kommunikációs és vészhelyzeti kommunikációs megoldásokat, ahol indokolt?",
                ArticleReference = "Article 21(2)(j)"
            }
        };
    }
}
