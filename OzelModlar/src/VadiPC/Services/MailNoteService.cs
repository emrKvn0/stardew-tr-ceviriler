using StardewModdingAPI;
using StardewValley;
using VadiPC.Models;

namespace VadiPC.Services;

public sealed class MailNoteService
{
    private static readonly (string Sender, string SubjEn, string BodyEn, string SubjTr, string BodyTr)[] CozyVillagerMails =
    {
        ("Robin",
            "Congrats on your new computer!",
            "Hey! That ValleyPC setup in your farmhouse looks awesome. Whenever you need wood or stone, you can order through ValleyMarket or stop by my shop anytime.",
            "Yeni bilgisayarın hayırlı olsun!",
            "Selam! Eve kurduğun VadiPC harika görünüyor. İnşaat malzemesi lazım olursa VadiMarket üzerinden ya da doğrudan dükkanımdan her zaman ulaşabilirsin."),
        ("Pierre",
            "Seasonal seed stock updated",
            "Hello farmer! Don't let your fields sit empty this season. You can build a cart in ValleyMarket and schedule next-morning delivery in one click.",
            "Mevsimlik tohum stoğu güncellendi",
            "Merhaba çiftçi! Yeni mevsimde tarlanı boş bırakma. VadiMarket üzerinden tek tıkla sepet oluşturup ertesi sabaha kargo isteyebilirsin."),
        ("Clint",
            "Keep an eye on your coal & ore",
            "Don't let your furnaces go cold! Check the Farm & Stock app to spot low coal and ore before you run out.",
            "Kömür ve cevher stoklarını takip et",
            "Fırınların boş kalmasın! Çiftlik & Stok uygulamasından kömür ve cevher seviyelerini kontrol edip kritik seviyeye inmeden sipariş verebilirsin."),
        ("Willy",
            "Good fishing down by the beach",
            "Ahoy friend! Before you cast your line, take a quick look at ValleyRadar to see which missing fish are biting right now.",
            "Sahilde bugün bereket var",
            "Selam dostum! Olta atmadan önce VadiRadar uygulamasına bir göz at, o saatte hangi eksik balıkların çıktığını anında görürsün."),
        ("Gus",
            "Greetings from the Stardrop Saloon",
            "After a long day on the farm, put on a cozy track in ValleyMusic and unwind with a quick game in ValleyArcade!",
            "Yıldızçiyi Salonu'ndan selamlar",
            "Yoğun bir çiftlik gününün ardından VadiMüzik'ten keyifli bir şarkı açıp VadiArcade'de biraz kafa dağıtmayı unutma!")
    };

    private readonly SaveStateService SaveService;

    public MailNoteService(SaveStateService saveService)
    {
        this.SaveService = saveService;
    }

    public PcSaveState State => this.SaveService.State;
    public int UnreadMailCount => this.State.Emails.Count(e => !e.IsRead);

    public void EnsureWelcomeMail()
    {
        if (this.State.WelcomeMailSent)
            return;

        this.State.WelcomeMailSent = true;
        bool tr = Loc.IsTurkish;
        this.SendMail(
            tr ? "VadiOS" : "ValleyOS",
            tr ? "Sistem" : "System",
            tr ? "VadiOS 2.1'e Hoş Geldin!" : "Welcome to ValleyOS 2.1!",
            tr
                ? "Yeni çiftlik bilgisayarına hoş geldin!\n\nBu gelen kutusuna her sabah:\n• VadiMarket kargo teslimatların ve Günün Flaş Fırsatları,\n• VadiBank günlük faiz & taksit raporların,\n• Gerçek olaylara bağlı VadiBorsa haberlerin,\n• Festival ve doğum günü hatırlatmaların düşer."
                : "Welcome to your new farm computer!\n\nEvery morning you will receive:\n• ValleyMarket cargo deliveries & Daily Flash Deals,\n• ValleyBank daily interest & loan summaries,\n• Event-driven ValleyStocks market news,\n• Festival & villager birthday reminders.");
    }

    public void SendMail(string sender, string category, string subject, string body)
    {
        this.State.Emails.Insert(0, new VadiEmail
        {
            Sender = sender,
            Category = category,
            Subject = subject,
            Body = body,
            DateLabel = SaveStateService.GetTurkishDateLabel(),
            IsRead = false
        });

        if (this.State.Emails.Count > 50)
            this.State.Emails.RemoveRange(50, this.State.Emails.Count - 50);

        this.SaveService.Save();
    }

    public void MarkRead(string emailId)
    {
        var mail = this.State.Emails.FirstOrDefault(e => e.Id == emailId);
        if (mail is not null && !mail.IsRead)
        {
            mail.IsRead = true;
            this.SaveService.Save();
        }
    }

    public void MarkAllRead()
    {
        bool changed = false;
        foreach (var m in this.State.Emails)
        {
            if (!m.IsRead) { m.IsRead = true; changed = true; }
        }
        if (changed)
            this.SaveService.Save();
    }

    public void DeleteMail(string emailId)
    {
        this.State.Emails.RemoveAll(e => e.Id == emailId);
        this.SaveService.Save();
    }

    public void ProcessDailyMails(int currentTotalDays, List<string> bankNotes, int arrivedCargoCount, string borsaNews, List<string> flashDeals, bool forceSim = false)
    {
        this.EnsureWelcomeMail();
        if (!forceSim && this.State.LastDailyMailTotalDays >= currentTotalDays)
            return;

        bool tr = Loc.IsTurkish;

        if (arrivedCargoCount > 0)
        {
            this.SendMail(
                tr ? "VadiMarket" : "ValleyMarket",
                tr ? "Kargo" : "Cargo",
                tr ? $"Kargonuz ulaştı! ({arrivedCargoCount} adet)" : $"Your cargo arrived! ({arrivedCargoCount} items)",
                tr
                    ? $"VadiMarket üzerinden verdiğiniz {arrivedCargoCount} adetlik siparişiniz sabah teslimatıyla ulaştı.\n\nVadiMarket -> Kargo Kutusu sekmesinden tek tıkla envanterinize alabilirsiniz."
                    : $"Your ValleyMarket order of {arrivedCargoCount} items has arrived!\n\nOpen ValleyMarket -> Cargo Box to claim them into your inventory.");
        }

        if (flashDeals.Count > 0)
        {
            this.SendMail(
                tr ? "VadiMarket" : "ValleyMarket",
                tr ? "Fırsat" : "Deals",
                tr ? "Günün Flaş İndirimleri Başladı!" : "Today's Flash Deals Are Live!",
                (tr ? "Bugün sadece VadiMarket'e özel indirimli ürünler:\n\n• " : "Today's exclusive ValleyMarket Flash Deals:\n\n• ") +
                string.Join("\n• ", flashDeals) +
                (tr ? "\n\nAyrıca 25+ toptan alımda %5, 100+ alımda %12 ekstra indirim var!" : "\n\nPlus enjoy 5% bulk discount on 25+ and 12% off on 100+ items!"));
        }

        if (bankNotes.Count > 0)
        {
            this.SendMail(
                tr ? "VadiBank" : "ValleyBank",
                tr ? "Finans" : "Finance",
                tr ? "Günlük Hesap & Faiz Özeti" : "Daily Account & Interest Summary",
                (tr ? "Bugünkü otomatik VadiBank hesap hareketleriniz:\n\n• " : "Today's automatic ValleyBank summary:\n\n• ") +
                string.Join("\n• ", bankNotes) +
                $"\n\n{(tr ? "Güncel Mevduat" : "Current Deposit")}: {Loc.FormatGold(this.State.BankBalance)}");
        }

        var bdaysToday = Utility.getAllCharacters()
            .Where(n => n is not null && n.CanSocialize && n.isBirthday())
            .Select(n => n.displayName ?? n.Name)
            .Distinct()
            .ToList();

        bool isFestivalToday = Utility.isFestivalDay(Game1.dayOfMonth, Game1.season);
        bool isFestivalTomorrow = Game1.dayOfMonth < 28 && Utility.isFestivalDay(Game1.dayOfMonth + 1, Game1.season);

        if (bdaysToday.Count > 0 || isFestivalToday || isFestivalTomorrow)
        {
            var lines = new List<string>();
            if (isFestivalToday) lines.Add(tr ? "• BUGÜN KASABADA FESTİVAL VAR! Katılmayı unutma." : "• FESTIVAL TODAY IN TOWN! Don't miss it.");
            if (isFestivalTomorrow) lines.Add(tr ? "• Yarın kasabada festival günü!" : "• Festival in town tomorrow!");
            if (bdaysToday.Count > 0) lines.Add((tr ? "• Bugün doğum günü: " : "• Birthdays today: ") + string.Join(", ", bdaysToday));

            this.SendMail(
                tr ? "Pelikan Belediyesi" : "Pelican Town Hall",
                tr ? "Hatırlatma" : "Reminder",
                tr ? "Günün Etkinlik & Doğum Günü Bülteni" : "Events & Birthdays Bulletin",
                string.Join("\n\n", lines));
        }

        if (forceSim || currentTotalDays % 3 == 0)
        {
            var msg = CozyVillagerMails[Math.Abs(currentTotalDays) % CozyVillagerMails.Length];
            if (tr)
                this.SendMail(msg.Sender, "Köylü", msg.SubjTr, msg.BodyTr + $"\n\nGünün Borsa Bülteni:\n{borsaNews}");
            else
                this.SendMail(msg.Sender, "Villager", msg.SubjEn, msg.BodyEn + $"\n\nToday's Stock Market News:\n{borsaNews}");
        }

        if (!forceSim)
            this.State.LastDailyMailTotalDays = currentTotalDays;

        this.SaveService.Save();
    }

    // --- VadiNot (Yapılacaklar) ---
    public void AddNote(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        this.State.Notes.Insert(0, new TodoNoteItem
        {
            Text = text.Trim(),
            IsDone = false,
            CreatedDate = SaveStateService.GetTurkishDateLabel()
        });
        this.SaveService.Save();
    }

    public void ToggleNote(string id)
    {
        var item = this.State.Notes.FirstOrDefault(n => n.Id == id);
        if (item is not null)
        {
            item.IsDone = !item.IsDone;
            this.SaveService.Save();
        }
    }

    public void DeleteNote(string id)
    {
        this.State.Notes.RemoveAll(n => n.Id == id);
        this.SaveService.Save();
    }

    public void ClearCompletedNotes()
    {
        this.State.Notes.RemoveAll(n => n.IsDone);
        this.SaveService.Save();
    }

    // --- LiveStateExporter live_summary.md Okuyucu ---
    public bool IsLiveStateAvailable => this.ReadLiveStatePriorities().found;

    public (bool found, string sourcePath, List<string> priorityLines) ReadLiveStatePriorities()
    {
        var candidates = new List<string>();
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string svDir = Path.Combine(appData, "StardewValley");

        candidates.Add(Path.Combine(svDir, "live_summary.md"));
        if (!string.IsNullOrWhiteSpace(Constants.SaveFolderName))
            candidates.Add(Path.Combine(svDir, "Saves", Constants.SaveFolderName, "live_summary.md"));
        if (!string.IsNullOrWhiteSpace(Constants.GamePath))
            candidates.Add(Path.Combine(Constants.GamePath, "Mods", "LiveStateExporter", "live_summary.md"));

        string? newest = candidates
            .Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();

        if (newest is null)
            return (false, "", new());

        try
        {
            var lines = new List<string>();
            bool capturing = false;
            foreach (string raw in File.ReadLines(newest))
            {
                string line = raw.Trim();
                if (line.StartsWith("## 1.") || line.StartsWith("## 2.") || line.StartsWith("## 3."))
                {
                    capturing = true;
                    lines.Add(line.Replace("## ", "").Trim());
                    continue;
                }
                if (line.StartsWith("## ") && capturing)
                {
                    capturing = false;
                    continue;
                }
                if (capturing && (line.StartsWith("-") || line.StartsWith("*")))
                {
                    lines.Add("  • " + line.TrimStart('-', '*', ' ').Replace("**", ""));
                }
                if (lines.Count >= 28)
                    break;
            }
            return (true, newest, lines);
        }
        catch
        {
            return (false, "", new());
        }
    }
}
