using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace VadiPC.UI;

public interface IOsAppView
{
    string AppId { get; }
    string Title { get; }
    int IconIndex { get; }
    bool IsTextInputFocused { get; }

    void OnOpened();
    void OnHotReload();
    void Update(GameTime time) { }
    void ReceiveTextInput(char character);
    void ReceiveKeyPress(Keys key);
    void ReceiveScrollWheel(int direction);
    void HandleLeftClick(Rectangle contentArea, int x, int y);
    void HandleRightClick(Rectangle contentArea, int x, int y) { }
    void HandleLeftClickHeld(Rectangle contentArea, int x, int y);
    void HandleReleaseLeftClick(int x, int y);
    void Draw(SpriteBatch b, Rectangle contentArea, int mouseX, int mouseY);
    void DrawOverlay(SpriteBatch b, Rectangle contentArea, int mouseX, int mouseY) { }
    Item? GetHoveredItem() => null;
}
