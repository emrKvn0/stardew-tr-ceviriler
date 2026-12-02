using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Minigames;
using VadiPC.Config;
using VadiPC.Services;

namespace VadiPC.UI.Apps;

public sealed class VadiArcadeView : IOsAppView
{
    private readonly SaveStateService SaveService;
    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;
    private readonly Action ClosePcMenu;

    private int ActiveTab; // 0: Yılan (Snake), 1: Mayın Tarlası, 2: Salon Klasikleri

    // --- SNAKE ---
    private const int SnakeCols = 22;
    private const int SnakeRows = 14;
    private readonly List<Point> SnakeBody = new();
    private Point SnakeDir = new(1, 0);
    private Point NextSnakeDir = new(1, 0);
    private Point SnakeFood = new(12, 7);
    private bool SnakeRunning;
    private bool SnakeGameOver;
    private int SnakeScore;
    private double SnakeStepAccum;

    // --- MINESWEEPER ---
    private const int MineCols = 12;
    private const int MineRows = 10;
    private const int MineTotal = 18;
    private readonly bool[,] IsMine = new bool[MineCols, MineRows];
    private readonly bool[,] Revealed = new bool[MineCols, MineRows];
    private readonly bool[,] Flagged = new bool[MineCols, MineRows];
    private readonly int[,] AdjCount = new int[MineCols, MineRows];
    private bool MineGenerated;
    private bool MineGameOver;
    private bool MineWon;
    private Rectangle MineBoardRect = Rectangle.Empty;

    public string AppId => "arcade";
    public string Title => Loc.Get("app.arcade.title");
    public int IconIndex => OsThemeRenderer.IconArcade;
    public bool IsTextInputFocused => false;

    public VadiArcadeView(SaveStateService saveService, HotReloadManager hotReload, Action<string, bool> notify, Action closePcMenu)
    {
        this.SaveService = saveService;
        this.HotReload = hotReload;
        this.Notify = notify;
        this.ClosePcMenu = closePcMenu;
        this.ResetSnake(autoStart: false);
        this.ResetMinesweeper();
    }

    public void OnOpened() { }
    public void OnHotReload() { }
    public void ReceiveTextInput(char character) { }
    public void ReceiveScrollWheel(int direction) { }
    public void HandleLeftClickHeld(Rectangle contentArea, int x, int y) { }
    public void HandleReleaseLeftClick(int x, int y) { }

    public void Update(GameTime time)
    {
        if (this.ActiveTab != 0 || !this.SnakeRunning || this.SnakeGameOver)
            return;

        double interval = Math.Max(0.065, 0.145 - this.SnakeScore * 0.0025);
        this.SnakeStepAccum += time.ElapsedGameTime.TotalSeconds;
        if (this.SnakeStepAccum >= interval)
        {
            this.SnakeStepAccum = 0;
            this.StepSnake();
        }
    }

    public void ReceiveKeyPress(Keys key)
    {
        if (this.ActiveTab != 0)
            return;

        if (key == Keys.Space)
        {
            if (this.SnakeGameOver) this.ResetSnake(autoStart: true);
            else this.SnakeRunning = !this.SnakeRunning;
            return;
        }

        Point desired = key switch
        {
            Keys.W or Keys.Up => new Point(0, -1),
            Keys.S or Keys.Down => new Point(0, 1),
            Keys.A or Keys.Left => new Point(-1, 0),
            Keys.D or Keys.Right => new Point(1, 0),
            _ => Point.Zero
        };

        if (desired != Point.Zero)
        {
            if (!this.SnakeRunning && !this.SnakeGameOver)
                this.SnakeRunning = true;

            // Ters yöne anında dönmeyi engelle
            if (desired.X + this.SnakeDir.X != 0 || desired.Y + this.SnakeDir.Y != 0)
                this.NextSnakeDir = desired;
        }
    }

    public void HandleLeftClick(Rectangle area, int x, int y)
    {
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        int tabW = 216;
        for (int i = 0; i < 3; i++)
        {
            Rectangle tr = new(pad.X + i * (tabW + 8), pad.Y, tabW, 36);
            if (tr.Contains(x, y))
            {
                this.ActiveTab = i;
                if (i != 0) this.SnakeRunning = false;
                Game1.playSound("smallSelect");
                return;
            }
        }

        Rectangle body = new(pad.X, pad.Y + 46, pad.Width, pad.Height - 46);
        if (this.ActiveTab == 0)
            this.HandleSnakeClick(body, x, y);
        else if (this.ActiveTab == 1)
            this.HandleMinesweeperClick(body, x, y, rightClick: false);
        else
            this.HandleClassicsClick(body, x, y);
    }

    public void HandleRightClick(Rectangle area, int x, int y)
    {
        if (this.ActiveTab != 1)
            return;
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        Rectangle body = new(pad.X, pad.Y + 46, pad.Width, pad.Height - 46);
        this.HandleMinesweeperClick(body, x, y, rightClick: true);
    }

    // =========================================================================
    // SNAKE LOGIC
    // =========================================================================
    private void ResetSnake(bool autoStart)
    {
        this.SnakeBody.Clear();
        this.SnakeBody.Add(new Point(8, 7));
        this.SnakeBody.Add(new Point(7, 7));
        this.SnakeBody.Add(new Point(6, 7));
        this.SnakeDir = new Point(1, 0);
        this.NextSnakeDir = new Point(1, 0);
        this.SnakeScore = 0;
        this.SnakeGameOver = false;
        this.SnakeRunning = autoStart;
        this.SnakeStepAccum = 0;
        this.SpawnSnakeFood();
    }

    private void SpawnSnakeFood()
    {
        for (int tries = 0; tries < 200; tries++)
        {
            var pt = new Point(Random.Shared.Next(SnakeCols), Random.Shared.Next(SnakeRows));
            if (!this.SnakeBody.Contains(pt))
            {
                this.SnakeFood = pt;
                return;
            }
        }
    }

    private void StepSnake()
    {
        this.SnakeDir = this.NextSnakeDir;
        Point head = this.SnakeBody[0];
        Point next = new(head.X + this.SnakeDir.X, head.Y + this.SnakeDir.Y);

        if (next.X < 0 || next.X >= SnakeCols || next.Y < 0 || next.Y >= SnakeRows || this.SnakeBody.Contains(next))
        {
            this.SnakeGameOver = true;
            this.SnakeRunning = false;
            Game1.playSound("cancel");
            if (this.SnakeScore > this.SaveService.State.SnakeHighScore)
            {
                this.SaveService.State.SnakeHighScore = this.SnakeScore;
                this.SaveService.Save();
                this.Notify(Loc.IsTurkish ? $"YENİ YILAN REKORU: {this.SnakeScore}!" : $"NEW SNAKE HIGH SCORE: {this.SnakeScore}!", true);
            }
            return;
        }

        this.SnakeBody.Insert(0, next);
        if (next == this.SnakeFood)
        {
            this.SnakeScore += 10;
            Game1.playSound("coin");
            this.SpawnSnakeFood();
        }
        else
        {
            this.SnakeBody.RemoveAt(this.SnakeBody.Count - 1);
        }
    }

    private void HandleSnakeClick(Rectangle body, int x, int y)
    {
        Rectangle startBtn = new(body.X, body.Y, 190, 36);
        Rectangle resetBtn = new(startBtn.Right + 10, body.Y, 170, 36);

        if (startBtn.Contains(x, y))
        {
            if (this.SnakeGameOver) this.ResetSnake(autoStart: true);
            else this.SnakeRunning = !this.SnakeRunning;
            Game1.playSound("smallSelect");
        }
        else if (resetBtn.Contains(x, y))
        {
            this.ResetSnake(autoStart: true);
            Game1.playSound("smallSelect");
        }
    }

    // =========================================================================
    // MINESWEEPER LOGIC
    // =========================================================================
    private void ResetMinesweeper()
    {
        Array.Clear(this.IsMine);
        Array.Clear(this.Revealed);
        Array.Clear(this.Flagged);
        Array.Clear(this.AdjCount);
        this.MineGenerated = false;
        this.MineGameOver = false;
        this.MineWon = false;
    }

    private void GenerateMinesSafe(int safeX, int safeY)
    {
        int placed = 0;
        while (placed < MineTotal)
        {
            int mx = Random.Shared.Next(MineCols);
            int my = Random.Shared.Next(MineRows);
            if (this.IsMine[mx, my] || (Math.Abs(mx - safeX) <= 1 && Math.Abs(my - safeY) <= 1))
                continue;
            this.IsMine[mx, my] = true;
            placed++;
        }

        for (int cx = 0; cx < MineCols; cx++)
        {
            for (int cy = 0; cy < MineRows; cy++)
            {
                int count = 0;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int nx = cx + dx, ny = cy + dy;
                        if (nx >= 0 && nx < MineCols && ny >= 0 && ny < MineRows && this.IsMine[nx, ny])
                            count++;
                    }
                this.AdjCount[cx, cy] = count;
            }
        }
        this.MineGenerated = true;
    }

    private void FloodReveal(int sx, int sy)
    {
        var q = new Queue<Point>();
        q.Enqueue(new Point(sx, sy));
        while (q.Count > 0)
        {
            var p = q.Dequeue();
            if (p.X < 0 || p.X >= MineCols || p.Y < 0 || p.Y >= MineRows)
                continue;
            if (this.Revealed[p.X, p.Y] || this.Flagged[p.X, p.Y])
                continue;

            this.Revealed[p.X, p.Y] = true;
            if (this.AdjCount[p.X, p.Y] == 0)
            {
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (dx != 0 || dy != 0)
                            q.Enqueue(new Point(p.X + dx, p.Y + dy));
            }
        }
    }

    private void HandleMinesweeperClick(Rectangle body, int x, int y, bool rightClick)
    {
        if (!rightClick)
        {
            Rectangle resetBtn = new(body.X, body.Y, 160, 34);
            if (resetBtn.Contains(x, y))
            {
                this.ResetMinesweeper();
                Game1.playSound("smallSelect");
                return;
            }
        }

        if (this.MineGameOver || this.MineWon || !this.MineBoardRect.Contains(x, y))
            return;

        int cellSize = this.MineBoardRect.Width / MineCols;
        int gx = (x - this.MineBoardRect.X) / cellSize;
        int gy = (y - this.MineBoardRect.Y) / cellSize;
        if (gx < 0 || gx >= MineCols || gy < 0 || gy >= MineRows)
            return;

        if (rightClick)
        {
            if (!this.Revealed[gx, gy])
            {
                this.Flagged[gx, gy] = !this.Flagged[gx, gy];
                Game1.playSound("smallSelect");
            }
            return;
        }

        if (this.Flagged[gx, gy] || this.Revealed[gx, gy])
            return;

        if (!this.MineGenerated)
            this.GenerateMinesSafe(gx, gy);

        if (this.IsMine[gx, gy])
        {
            this.MineGameOver = true;
            for (int cx = 0; cx < MineCols; cx++)
                for (int cy = 0; cy < MineRows; cy++)
                    if (this.IsMine[cx, cy]) this.Revealed[cx, cy] = true;
            Game1.playSound("explosion");
            this.Notify(Loc.IsTurkish ? "Mayına bastın! Tekrar dene." : "You hit a mine! Try again.", false);
            return;
        }

        this.FloodReveal(gx, gy);
        Game1.playSound("smallSelect");

        int unrevealedSafe = 0;
        for (int cx = 0; cx < MineCols; cx++)
            for (int cy = 0; cy < MineRows; cy++)
                if (!this.IsMine[cx, cy] && !this.Revealed[cx, cy])
                    unrevealedSafe++;

        if (unrevealedSafe == 0)
        {
            this.MineWon = true;
            this.SaveService.State.MinesweeperWins++;
            this.SaveService.Save();
            Game1.playSound("newRecord");
            this.Notify(Loc.IsTurkish
                ? $"Tebrikler! Mayın Tarlası temizlendi! (Toplam galibiyet: {this.SaveService.State.MinesweeperWins})"
                : $"Cleared Minesweeper! (Total wins: {this.SaveService.State.MinesweeperWins})", true);
        }
    }

    private void HandleClassicsClick(Rectangle body, int x, int y)
    {
        int cardW = Math.Min(420, (body.Width - 20) / 2);
        Rectangle c1 = new(body.X, body.Y + 12, cardW, 200);
        Rectangle c2 = new(c1.Right + 20, body.Y + 12, cardW, 200);

        Rectangle b1 = new(c1.X + 20, c1.Bottom - 54, c1.Width - 40, 38);
        Rectangle b2 = new(c2.X + 20, c2.Bottom - 54, c2.Width - 40, 38);

        if (b1.Contains(x, y))
        {
            try
            {
                this.ClosePcMenu();
                Game1.currentMinigame = new MineCart(0, 3);
            }
            catch (Exception ex)
            {
                this.Notify($"Junimo Kart başlatılamadı: {ex.Message}", false);
            }
            return;
        }

        if (b2.Contains(x, y))
        {
            try
            {
                this.ClosePcMenu();
                Game1.currentMinigame = new AbigailGame();
            }
            catch (Exception ex)
            {
                this.Notify($"Prairie King başlatılamadı: {ex.Message}", false);
            }
        }
    }

    // =========================================================================
    // DRAW
    // =========================================================================
    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);

        string[] tabs = { Loc.Get("arcade.tab.snake"), Loc.Get("arcade.tab.mine"), Loc.Get("arcade.tab.classics") };
        int tabW = 216;
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = this.ActiveTab == i;
            Rectangle tr = new(pad.X + i * (tabW + 8), pad.Y, tabW, 36);
            OsThemeRenderer.DrawButton(b, tr, tabs[i], active ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, active ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, active);
        }

        Rectangle body = new(pad.X, pad.Y + 46, pad.Width, pad.Height - 46);
        if (this.ActiveTab == 0)
            this.DrawSnake(b, body, mouseX, mouseY, theme);
        else if (this.ActiveTab == 1)
            this.DrawMinesweeper(b, body, mouseX, mouseY, theme);
        else
            this.DrawClassics(b, body, mouseX, mouseY, theme);
    }

    private void DrawSnake(SpriteBatch b, Rectangle body, int mouseX, int mouseY, PcThemeConfig theme)
    {
        Rectangle startBtn = new(body.X, body.Y, 190, 36);
        Rectangle resetBtn = new(startBtn.Right + 10, body.Y, 170, 36);
        string startLbl = this.SnakeRunning
            ? (Loc.IsTurkish ? "Duraklat (Space)" : "Pause (Space)")
            : (Loc.IsTurkish ? "Başlat (Space)" : "Start (Space)");
        OsThemeRenderer.DrawButton(b, startBtn, startLbl, theme.Success * 0.28f, theme.Success * 0.48f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);
        OsThemeRenderer.DrawButton(b, resetBtn, Loc.IsTurkish ? "Yeniden Başlat" : "Restart", theme.CardBg, theme.CardHover, theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f);

        string hud = Loc.IsTurkish
            ? $"Skor: {this.SnakeScore}  |  Rekor: {this.SaveService.State.SnakeHighScore}  |  WASD / Ok"
            : $"Score: {this.SnakeScore}  |  Best: {this.SaveService.State.SnakeHighScore}  |  WASD / Arrows";
        OsThemeRenderer.DrawText(b, Game1.smallFont, hud, new Vector2(resetBtn.Right + 16, body.Y + 6), theme.Warning, 1f);

        int availW = body.Width;
        int availH = body.Height - 46;
        int cell = Math.Max(16, Math.Min(availW / SnakeCols, availH / SnakeRows));
        int boardW = cell * SnakeCols;
        int boardH = cell * SnakeRows;
        Rectangle board = new(body.X + (availW - boardW) / 2, body.Y + 44 + (availH - boardH) / 2, boardW, boardH);

        OsThemeRenderer.DrawPanel(b, board, theme.Sidebar, theme.Accent * 0.65f, 2);

        for (int c = 1; c < SnakeCols; c++)
            OsThemeRenderer.DrawRect(b, new Rectangle(board.X + c * cell, board.Y, 1, boardH), theme.WindowBorder * 0.25f);
        for (int r = 1; r < SnakeRows; r++)
            OsThemeRenderer.DrawRect(b, new Rectangle(board.X, board.Y + r * cell, boardW, 1), theme.WindowBorder * 0.25f);

        Rectangle foodRect = new(board.X + this.SnakeFood.X * cell + 3, board.Y + this.SnakeFood.Y * cell + 3, cell - 6, cell - 6);
        OsThemeRenderer.DrawRect(b, foodRect, theme.Danger);
        OsThemeRenderer.DrawBorder(b, foodRect, theme.Warning, 2);

        for (int i = 0; i < this.SnakeBody.Count; i++)
        {
            var pt = this.SnakeBody[i];
            Rectangle seg = new(board.X + pt.X * cell + 2, board.Y + pt.Y * cell + 2, cell - 4, cell - 4);
            OsThemeRenderer.DrawRect(b, seg, i == 0 ? theme.Accent : theme.Success * (1f - Math.Min(0.45f, i * 0.02f)));
        }

        if (this.SnakeGameOver || !this.SnakeRunning)
        {
            Rectangle overlay = new(board.Center.X - 210, board.Center.Y - 36, 420, 72);
            OsThemeRenderer.DrawPanel(b, overlay, theme.TitleBar * 0.94f, this.SnakeGameOver ? theme.Danger : theme.Accent, 2);
            string msg = this.SnakeGameOver
                ? (Loc.IsTurkish ? $"OYUN BİTTİ! Skor: {this.SnakeScore}" : $"GAME OVER! Score: {this.SnakeScore}")
                : (Loc.IsTurkish ? "Başlamak için WASD / Space bas" : "Press WASD or Space to start");
            OsThemeRenderer.DrawText(b, Game1.smallFont, msg, new Vector2(overlay.X + 20, overlay.Y + 20), this.SnakeGameOver ? theme.Danger : theme.TextPrimary, 1f);
        }
    }

    private void DrawMinesweeper(SpriteBatch b, Rectangle body, int mouseX, int mouseY, PcThemeConfig theme)
    {
        int flags = 0;
        for (int cx = 0; cx < MineCols; cx++)
            for (int cy = 0; cy < MineRows; cy++)
                if (this.Flagged[cx, cy]) flags++;

        OsThemeRenderer.DrawButton(b, new Rectangle(body.X, body.Y, 160, 36), Loc.IsTurkish ? "Yeni Oyun" : "New Game", theme.Accent * 0.25f, theme.Accent * 0.45f, theme.Accent, theme.TextPrimary, mouseX, mouseY, 1f);
        string status = this.MineWon
            ? (Loc.IsTurkish ? "KAZANDIN!" : "YOU WIN!")
            : (this.MineGameOver
                ? (Loc.IsTurkish ? "PATLADIN!" : "BOOM!")
                : (Loc.IsTurkish
                    ? $"Mayın: {MineTotal - flags}  |  Sol: Aç  |  Sağ: Bayrak  |  Galibiyet: {this.SaveService.State.MinesweeperWins}"
                    : $"Mines: {MineTotal - flags}  |  L-Click: Dig  |  R-Click: Flag  |  Wins: {this.SaveService.State.MinesweeperWins}"));
        OsThemeRenderer.DrawText(b, Game1.smallFont, status, new Vector2(body.X + 178, body.Y + 6), this.MineWon ? theme.Success : (this.MineGameOver ? theme.Danger : theme.TextPrimary), 1f);

        int availW = body.Width;
        int availH = body.Height - 48;
        int cell = Math.Max(26, Math.Min(availW / MineCols, availH / MineRows));
        int bw = cell * MineCols;
        int bh = cell * MineRows;
        this.MineBoardRect = new Rectangle(body.X + (availW - bw) / 2, body.Y + 46 + (availH - bh) / 2, bw, bh);

        OsThemeRenderer.DrawPanel(b, this.MineBoardRect, theme.Sidebar, theme.WindowBorder, 2);

        Color[] numColors = { Color.Transparent, new Color(96, 165, 250), new Color(52, 211, 153), new Color(248, 113, 113), new Color(192, 132, 252), new Color(251, 191, 36), Color.Cyan, Color.White, Color.Gray };

        for (int cx = 0; cx < MineCols; cx++)
        {
            for (int cy = 0; cy < MineRows; cy++)
            {
                Rectangle cellRect = new(this.MineBoardRect.X + cx * cell + 1, this.MineBoardRect.Y + cy * cell + 1, cell - 2, cell - 2);
                bool rev = this.Revealed[cx, cy];
                bool flg = this.Flagged[cx, cy];
                bool hov = !rev && cellRect.Contains(mouseX, mouseY);

                if (rev)
                {
                    if (this.IsMine[cx, cy])
                    {
                        OsThemeRenderer.DrawPanel(b, cellRect, theme.Danger * 0.45f, theme.Danger, 1);
                        OsThemeRenderer.DrawText(b, Game1.smallFont, "*", new Vector2(cellRect.Center.X - 6, cellRect.Center.Y - 12), Color.White, 1f);
                    }
                    else
                    {
                        OsThemeRenderer.DrawPanel(b, cellRect, theme.WindowBg, theme.WindowBorder * 0.4f, 1);
                        int n = this.AdjCount[cx, cy];
                        if (n > 0)
                            OsThemeRenderer.DrawText(b, Game1.smallFont, n.ToString(), new Vector2(cellRect.Center.X - 6, cellRect.Center.Y - 12), numColors[Math.Clamp(n, 0, 8)], 1f);
                    }
                }
                else
                {
                    OsThemeRenderer.DrawPanel(b, cellRect, hov ? theme.CardHover : theme.CardBg, flg ? theme.Warning : theme.WindowBorder, 1);
                    if (flg)
                        OsThemeRenderer.DrawText(b, Game1.smallFont, "!", new Vector2(cellRect.Center.X - 4, cellRect.Center.Y - 12), theme.Warning, 1f);
                }
            }
        }
    }

    private void DrawClassics(SpriteBatch b, Rectangle body, int mouseX, int mouseY, PcThemeConfig theme)
    {
        int cardW = Math.Min(420, (body.Width - 20) / 2);
        Rectangle c1 = new(body.X, body.Y + 12, cardW, 200);
        Rectangle c2 = new(c1.Right + 20, body.Y + 12, cardW, 200);

        OsThemeRenderer.DrawPanel(b, c1, theme.CardBg, theme.Accent * 0.65f, 1);
        OsThemeRenderer.DrawText(b, Game1.smallFont, "Junimo Kart", new Vector2(c1.X + 20, c1.Y + 18), theme.Accent, 1f);
        OsThemeRenderer.DrawWrappedText(b, Game1.smallFont, Loc.IsTurkish ? "Salona gitmeden evindeki VadiPC'den doğrudan Junimo Kart oyna!" : "Launch Junimo Kart straight from your farmhouse ValleyPC!", new Rectangle(c1.X + 20, c1.Y + 58, c1.Width - 40, 80), theme.TextMuted, 1f);
        OsThemeRenderer.DrawButton(b, new Rectangle(c1.X + 20, c1.Bottom - 54, c1.Width - 40, 38), Loc.IsTurkish ? "Junimo Kart Başlat" : "Launch Junimo Kart", theme.Accent * 0.28f, theme.Accent * 0.48f, theme.Accent, theme.TextPrimary, mouseX, mouseY, 1f);

        OsThemeRenderer.DrawPanel(b, c2, theme.CardBg, theme.Warning * 0.65f, 1);
        OsThemeRenderer.DrawText(b, Game1.smallFont, "Journey of the Prairie King", new Vector2(c2.X + 20, c2.Y + 18), theme.Warning, 1f);
        OsThemeRenderer.DrawWrappedText(b, Game1.smallFont, Loc.IsTurkish ? "Klasik salon nişancı oyununu doğrudan bilgisayarından başlat!" : "Play the classic saloon twin-stick arcade shooter right at home!", new Rectangle(c2.X + 20, c2.Y + 58, c2.Width - 40, 80), theme.TextMuted, 1f);
        OsThemeRenderer.DrawButton(b, new Rectangle(c2.X + 20, c2.Bottom - 54, c2.Width - 40, 38), Loc.IsTurkish ? "Prairie King Başlat" : "Launch Prairie King", theme.Warning * 0.28f, theme.Warning * 0.48f, theme.Warning, theme.TextPrimary, mouseX, mouseY, 1f);
    }
}
