using System;
using System.Numerics;
using Plenum.App.Workflow;
using Plenum.Core.Vessel;
using Raylib_cs;

namespace Plenum.App.Ui;

public enum VesselChooserAction
{
    None,
    ChooseSphere,
    ChooseDomeWithBase,
    Cancel,
}

/// <summary>Modal chooser shown after dropping or launching a raw model file.</summary>
public sealed class VesselChooserDialog
{
    private const float PanelMaxWidth = 660f;
    private const float PanelHeight = 392f;
    private const float PanelMargin = 40f;
    private const float CardHeight = 176f;
    private const float FooterHeight = 62f;

    public PendingRawImport? Pending { get; private set; }

    public bool IsOpen => Pending is not null;

    public void Open(PendingRawImport pending)
    {
        ArgumentNullException.ThrowIfNull(pending);
        Pending = pending;
    }

    public void Close()
    {
        Pending = null;
    }

    public VesselChooserAction Update(
        int viewportWidth,
        int viewportHeight,
        Vector2 mouse,
        bool primaryPressed,
        bool escapePressed,
        bool sphereKeyPressed,
        bool domeKeyPressed)
    {
        if (Pending is null)
        {
            return VesselChooserAction.None;
        }

        if (escapePressed)
        {
            return VesselChooserAction.Cancel;
        }

        if (sphereKeyPressed)
        {
            return VesselChooserAction.ChooseSphere;
        }

        if (domeKeyPressed)
        {
            return VesselChooserAction.ChooseDomeWithBase;
        }

        if (primaryPressed)
        {
            Layout(viewportWidth, viewportHeight, out _, out Rectangle sphereCard, out Rectangle domeCard, out Rectangle cancelButton);
            if (Raylib.CheckCollisionPointRec(mouse, sphereCard))
            {
                return VesselChooserAction.ChooseSphere;
            }

            if (Raylib.CheckCollisionPointRec(mouse, domeCard))
            {
                return VesselChooserAction.ChooseDomeWithBase;
            }

            if (Raylib.CheckCollisionPointRec(mouse, cancelButton))
            {
                return VesselChooserAction.Cancel;
            }
        }

        return VesselChooserAction.None;
    }

    public void Draw(int viewportWidth, int viewportHeight)
    {
        if (Pending is null || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        Vector2 mouse = Raylib.GetMousePosition();
        Layout(viewportWidth, viewportHeight, out Rectangle panel, out Rectangle sphereCard, out Rectangle domeCard, out Rectangle cancelButton);

        Raylib.DrawRectangle(0, 0, viewportWidth, viewportHeight, new Color(3, 5, 9, 178));
        Raylib.DrawRectangleRounded(panel, 0.055f, 12, new Color(14, 20, 32, 244));
        Raylib.DrawRectangleRoundedLinesEx(panel, 0.055f, 12, 1.5f, new Color(112, 142, 190, 200));

        const string title = "CHOOSE A VESSEL";
        int titleWidth = Raylib.MeasureText(title, 26);
        Raylib.DrawText(title, (int)(panel.X + (panel.Width - titleWidth) / 2f), (int)panel.Y + 28, 26, new Color(236, 242, 255, 245));

        string subtitle = $"Place '{Pending.FileName}' inside...";
        int subtitleWidth = Raylib.MeasureText(subtitle, 17);
        Raylib.DrawText(subtitle, (int)(panel.X + (panel.Width - subtitleWidth) / 2f), (int)panel.Y + 66, 17, new Color(164, 182, 210, 235));

        bool sphereHover = Raylib.CheckCollisionPointRec(mouse, sphereCard);
        bool domeHover = Raylib.CheckCollisionPointRec(mouse, domeCard);
        DrawOptionCard(sphereCard, sphereHover, "Sphere", "Full spherical snow globe", VesselType.Sphere);
        DrawOptionCard(domeCard, domeHover, "Dome with Base", "Flat interior floor", VesselType.DomeWithBase);

        bool cancelHover = Raylib.CheckCollisionPointRec(mouse, cancelButton);
        Color cancelFill = cancelHover ? new Color(38, 48, 68, 245) : new Color(22, 30, 46, 230);
        Raylib.DrawRectangleRounded(cancelButton, 0.4f, 8, cancelFill);
        Raylib.DrawRectangleRoundedLinesEx(cancelButton, 0.4f, 8, 1f, new Color(110, 132, 170, 190));
        const string cancelText = "Cancel";
        int cancelTextWidth = Raylib.MeasureText(cancelText, 17);
        Raylib.DrawText(
            cancelText,
            (int)(cancelButton.X + (cancelButton.Width - cancelTextWidth) / 2f),
            (int)(cancelButton.Y + (cancelButton.Height - 17) / 2f),
            17,
            new Color(206, 216, 235, 235));

        const string hint = "Click an option or press 1 / 2    Esc cancels";
        int hintWidth = Raylib.MeasureText(hint, 15);
        Raylib.DrawText(hint, (int)(panel.X + (panel.Width - hintWidth) / 2f), (int)(panel.Y + panel.Height - 28), 15, new Color(132, 150, 178, 215));
    }

    private static void DrawOptionCard(Rectangle card, bool hovered, string label, string description, VesselType type)
    {
        Color fill = hovered ? new Color(30, 43, 66, 246) : new Color(19, 27, 42, 240);
        Color border = hovered ? new Color(188, 214, 255, 235) : new Color(88, 112, 152, 180);
        Raylib.DrawRectangleRounded(card, 0.12f, 10, fill);
        Raylib.DrawRectangleRoundedLinesEx(card, 0.12f, 10, hovered ? 2f : 1f, border);

        float centerX = card.X + card.Width / 2f;
        float iconY = card.Y + 54f;
        Color iconColor = hovered ? new Color(214, 230, 255, 235) : new Color(168, 190, 225, 220);
        if (type == VesselType.Sphere)
        {
            Raylib.DrawCircleV(new Vector2(centerX, iconY), 27f, new Color(iconColor.R, iconColor.G, iconColor.B, (byte)30));
            Raylib.DrawCircleLines((int)centerX, (int)iconY, 27f, iconColor);
            Raylib.DrawCircleLines((int)centerX, (int)iconY, 18f, new Color(iconColor.R, iconColor.G, iconColor.B, (byte)120));
        }
        else
        {
            Raylib.DrawCircleV(new Vector2(centerX, iconY - 4f), 23f, new Color(iconColor.R, iconColor.G, iconColor.B, (byte)30));
            Raylib.DrawCircleLines((int)centerX, (int)(iconY - 4f), 23f, iconColor);
            Raylib.DrawRectangle((int)(centerX - 30f), (int)(iconY + 8f), 60, 16, new Color(iconColor.R, iconColor.G, iconColor.B, (byte)40));
            Raylib.DrawRectangleLines((int)(centerX - 30f), (int)(iconY + 8f), 60, 16, iconColor);
        }

        int labelWidth = Raylib.MeasureText(label, 21);
        Raylib.DrawText(label, (int)(centerX - labelWidth / 2f), (int)(card.Y + 104f), 21, new Color(236, 242, 255, 245));
        int descriptionWidth = Raylib.MeasureText(description, 15);
        Raylib.DrawText(description, (int)(centerX - descriptionWidth / 2f), (int)(card.Y + 136f), 15, new Color(150, 168, 196, 225));
    }

    private static void Layout(
        int viewportWidth,
        int viewportHeight,
        out Rectangle panel,
        out Rectangle sphereCard,
        out Rectangle domeCard,
        out Rectangle cancelButton)
    {
        float width = MathF.Min(PanelMaxWidth, MathF.Max(360f, viewportWidth - PanelMargin * 2f));
        float height = MathF.Min(PanelHeight, MathF.Max(300f, viewportHeight - PanelMargin * 2f));
        float x = (viewportWidth - width) / 2f;
        float y = (viewportHeight - height) / 2f;
        panel = new Rectangle(x, y, width, height);

        float padding = 28f;
        float gap = 18f;
        float cardWidth = (width - padding * 2f - gap) / 2f;
        float cardY = y + 108f;
        sphereCard = new Rectangle(x + padding, cardY, cardWidth, CardHeight);
        domeCard = new Rectangle(x + padding + cardWidth + gap, cardY, cardWidth, CardHeight);

        const float cancelWidth = 150f;
        const float cancelHeight = 38f;
        float cancelX = x + (width - cancelWidth) / 2f;
        float cancelY = y + height - FooterHeight - cancelHeight / 2f - 8f;
        cancelButton = new Rectangle(cancelX, cancelY, cancelWidth, cancelHeight);
    }
}
