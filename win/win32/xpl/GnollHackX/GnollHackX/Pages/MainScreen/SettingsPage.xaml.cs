using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Reflection;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http.Headers;
using System.Net.Http;

using System.Threading;
using System.Text.RegularExpressions;
using static System.Net.Mime.MediaTypeNames;
using SkiaSharp;


#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Picker = Microsoft.Maui.Controls.Picker;
using Switch = Microsoft.Maui.Controls.Switch;
using Slider = Microsoft.Maui.Controls.Slider;
using Entry = Microsoft.Maui.Controls.Entry;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;
using SkiaSharp.Views.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Picker = Xamarin.Forms.Picker;
using Switch = Xamarin.Forms.Switch;
using Slider = Xamarin.Forms.Slider;
using Entry = Xamarin.Forms.Entry;
using GnollHackX.Pages.Game;
using GnollHackX.Controls;

namespace GnollHackX.Pages.MainScreen
#endif
{
    public partial class SettingsPage : CustomModalPage, ISpecialKeyPressHandlingPage, IMessagePopupPage, IGHGamepadHandlingPage, IGHGamepadPopupPage
    {
        private GamePage _gamePage;
        private GameMenuPage _gameMenuPage;
        private MainPage _mainPage;
        private bool _doChangeVolume = false;
        public Regex EngraveQuickTextValidationExpression { get; set; }
        public Regex XlogUserNameValidationExpression { get; set; }
        public Regex BonesAllowedUsersValidationExpression { get; set; }

        /* Ends the description of every setting in _saveFileSettings */
        private const string SaveFileSettingNote = "\n\n{{During a game:}} A change is saved in the save file only, so it applies just to that game. To change the default for new games, open Settings from the main menu.";

        /* The settings that a running game keeps in its save file; Settings opened during a game shows their labels in blue */
        private static readonly HashSet<string> _saveFileSettings = new HashSet<string>
        {
            "Starting and Gifted Pets", "Character Click Action", "Auto-Dig", "Ignore Stopping", "Right Mouse Button", "Middle Mouse Button",
        };

        private static readonly Dictionary<string, (string Tooltip, string Description)> _settingDescriptions = new Dictionary<string, (string Tooltip, string Description)>
        {
            { "GPU Acceleration", ("Toggle GPU vs CPU rendering. May crash on some systems.", "Enables and disables the GPU acceleration of the game. If disabled, the game uses CPU for rendering graphics. Note that GPU acceleration can cause crashes on some systems.") },
            { "Graphics", ("Switch between 2D tiles and ASCII text.", "Shows the game in 2D tile graphics or in ASCII text.") },
            { "Map FPS", ("Max refresh rate of the game map (typically 60 FPS).", "Determines the max refresh rate of the game. This can be used to save battery or to make the game smoother. The default refresh rate varies by device (typically 60 FPS).") },
            { "Animation Speed", ("Speed of the game's animations.", "Determines how fast attacks, spells, effects and scenery play. The game waits for them accordingly: half as long at Double, and twice as long at Half. Movement and on-screen texts always keep their speed.\n\nThe speeds offered depend on Map FPS, so that no picture of an animation is skipped or shown unevenly.") },
            { "Screen Resolution", ("Rendering resolution of the game map.", "Determines the rendering resolution of the game map.") },
            { "Screen Scale", ("Scale UI components larger or smaller.", "Custom scale to make UI components larger or smaller than normal.") },
            { "Menu and Text Size", ("Text size in menus, text windows and messages.", "Makes the text in menus, text windows and the message window larger, on top of **Screen Scale**, without enlarging the rest of the game screen.") },
            { "Windowed Mode", ("Run game in windowed or fullscreen mode.", "Determines if the game runs in windowed or fullscreen mode.") },
            { "Edge to Edge", ("Extend game screen over notches and cutouts.", "Determines whether the game screen extends over notches and similar areas.") },
            { "Avoid Rounded Corners", ("Keep controls clear of rounded screen corners.", "Moves the game's controls inward where the screen's rounded corners would cut them off. Uses the corner size the device reports, or a typical size if it reports none.") },
            { "Cursor Style", ("(ASCII only) How the player character is indicated.", "*(ASCII graphics only)* Determines the way how the player character is indicated in the game.") },
            { "Hide Navigation", ("Hide OS navigation buttons at the bottom of the screen.", "Determines whether to hide the operating system navigation buttons in the bottom of the screen.") },
            { "Hide Status Bar", ("Hide OS status bar at the top of the screen.", "Determines if the top status bar of the operating system is hidden.") },
            { "Show Battery", ("Display a battery icon in the status bar.", "Displays a battery icon in the status bar indicating the current battery level. A lightning bolt on the icon means that the battery is charging. A plug means that the device is plugged in, but the battery is full or its charging is paused.") },
            { "Show FPS", ("Display refresh rate (FPS) in the status bar.", "Displays a frames-per-second icon in the status bar indicating the current refresh rate of the game.") },
            { "Show Zoom", ("Display current zoom level in the status bar.", "Displays a zoom icon in the status bar indicating the current zoom level of the map.") },
            { "Silent Mode", ("Mute all game sounds and music.", "Game sounds and music are not played if turned on.") },
            { "Dark Mode", ("Toggle light or dark backgrounds for menus and text.", "**Off (Light mode):** Menu and text window backgrounds are light and texts are black.\n**On (Dark mode):** Menu and text window backgrounds are dark and texts are white.") },
            { "Tournament Mode", ("Enables specific settings required for tournaments.", "Toggles several other settings to values required by tournaments like [[Junethack]].") },
            { "Metric System", ("Display weights in metric (kg, g) instead of imperial.", "Enables the metric system, displaying weights in kilograms (`kg`), grams (`g`), or tons. If disabled (default), the game uses the imperial system, displaying weights in pounds (`lbs` / `lb`), ounces (`oz`), or hundredweights (`cwt`). Mirrors the `metric_system` option.") },
            { "Show Dice as Ranges", ("Show item damage as ranges (2-12) instead of dice (2d6).", "Converts traditional D&D-style dice notation (like `2d6`) into a simple range (like `2-12`) in item descriptions. If disabled, traditional XdY notation is used. Mirrors the `show_dice_as_ranges` option.") },
            { "Show Damage Formula", ("Show underlying dice formula for item damage.", "Shows the underlying dice formula (e.g., `1d6+2`) used to calculate an item's damage when examining it. Mirrors the `show_damage_formula` option.") },
            { "Menu Fade Effects", ("Toggle fade animations for menus (Android only).", "Determines whether the texts in the menu and text pages fade in and out when opening and closing the page. Only available on Android.") },
            { "Improved Menu Images", ("Use higher quality bilinear interpolation for menu images.", "**Off:** Nearest neighbour (faster but worse quality).\n**On:** Bilinear interpolation (slower but better quality).") },
            { "Highlighted Menu Keys", ("Color hotkeys based on light/dark mode.", "**Off:** Hotkeys are grayed.\n**On:** Hotkeys are colored black/white based on light/dark mode.") },
            { "Show Equipment Icons", ("Display equipment slot icons in inventory.", "Displays equipment slot icons in the inventory menu.") },
            { "Equipment Flip Animation", ("Enable 3D flip when switching inventory/equipment screens.", "Enables a 3D flip animation when moving between inventory and equipment screens.") },
            { "Worn Shows Equipment", ("Show graphical equipment screen when using the worn command.", "Determines whether the worn item command (`]`) shows a full graphical equipment screen with all body slots or a plain text list of currently worn items. Mirrors the `worn_shows_equipment` option.") },
            { "Starting and Gifted Pets", ("Start with a pet and receive gifted pets.", "Determines whether the player starts with a pet and receives gifted pets in special situations. Turn off the setting (or enable the option) if you are attempting a petless conduct. Mirrors the `pets_not_gifted` option (with inverted value)." + SaveFileSettingNote) },
            { "Allow Ghost Levels", ("Enable encountering ghosts of dead characters (bones files).", "Determines if the game uses so-called bones files of dead characters.") },
            { "Simple Command Layout", ("Show fewer command rows with extra commands in menus.", "**Off:** Shows two rows of commands in the bottom of the screen, and extra commands in more commands.\n**On:** Shows one row of commands and only the most important extra commands in more commands.") },
            { "Alternative Zoom Button", ("Show alternative zoom toggle on the map.", "Displays the alternative zoom toggle button in the top-right corner of the map.") },
            { "Travel Mode Button", ("Show travel mode toggle on the map.", "Displays the travel mode toggle button in the top-right corner of the map.") },
            { "Auto-Dig Button", ("Show auto-dig toggle on the map.", "Displays the auto-dig toggle button in the top-right corner of the map.") },
            { "Ignore Stopping Button", ("Show ignore stopping toggle on the map.", "Displays the ignore stopping toggle button in the top-right corner of the map.") },
            { "Desktop Buttons", ("Show Stats and Equipment alongside command buttons.", "Determines whether Stats and Equipment buttons are shown on the left and right side of command buttons.") },
            { "Skill Context Button", ("Show skill context button on the left.", "Determines whether to show the skill context button on the left side of the screen.") },
            { "Polearm Context Button", ("Show polearm context button on the left.", "Determines whether to show the polearm context button on the left side of the screen.") },
            { "Single Commands Page", ("Use one large commands page instead of categories.", "Uses a single large commands page instead of several categorized pages.") },
            { "Classic Status Bar", ("Use text-based NetHack style status bar instead of graphical.", "**Off:** Shows the modern graphical game status bar.\n**On:** Shows the game status bar in text in the NetHack style.") },
            { "Desktop Status Bar", ("Display ability scores and extra info on the status bar.", "Displays ability scores and other extra information on the status bar.") },
            { "Show Score", ("Display game score on the status bar.", "Displays the game score on the status bar.") },
            { "Show XP", ("Display experience points on the status bar.", "Displays experience points on the status bar.") },
            { "Right-Aligned on 2nd Row", ("Move score, XP, and gold to the 2nd status bar row.", "Moves the display location of score, experience points and gold to the 2nd status bar row.") },
            { "Show Status Screen", ("Toggle button for the status screen.", "Toggle for showing the status screen. The same as tapping the middle area of the status bar.") },
            { "Grid", ("Show grid lines on the map for easier tile visibility.", "Determines if the game shows grid lines in the game for easier tile position discernment.") },
            { "Grid Opacity", ("Adjust the transparency of map grid lines.", "Adjusts the opacity of the grid lines if they are shown.") },
            { "Hit Point Bars", ("Show HP bars under player, pets, and monsters.", "Determines if the game shows hit point bars under the player character, pets, and monsters.") },
            { "Damage Flash", ("Flash the map edges when you lose hit points or levels.", "**Off (default):** The map edges do not flash.\n**On:** The edges of the map flash red when you lose hit points, stronger with the share of your maximum hit points that you lose. Quick hits add up. If you lose a level, the flash is violet.\n\nThe edges flash at most twice a second. Uses a little more graphics power during a flash.") },
            { "Critical Health Glow", ("Make the map edges glow red when your health is critical.", "**Off:** The map edges do not glow for critical health.\n**On (default):** The edges of the map glow red for as long as the critical mark is shown. The glow slowly swells and ebbs, faster as your hit points run out, and is dark red if you have mummy rot. With more than one danger, the colors alternate.\n\nUses a little more graphics power while the glow is shown.") },
            { "Critical Status Glow", ("Make the map edges glow when a condition is about to kill you.", "**Off:** The map edges do not glow for deadly conditions.\n**On (default):** The edges of the map glow slowly in the color of the condition: golden for petrification, green for slime, blue for strangulation, cyan for suffocation, white for food poisoning, and crimson for terminal illness. With more than one danger, the colors alternate.\n\nUses a little more graphics power while the glow is shown.") },
            { "Orb Effects", ("Flash and glow the health orb for damage and dangers.", "**Off (default):** The health orb shows only your hit points.\n**On:** The glass of the health orb flashes red when you lose hit points, and violet when you lose a level. The orb glows red when your health is critical, and in the color of a condition that is about to kill you. With more than one danger, the colors alternate.\n\nHas no effect when the orbs are hidden.") },
            { "Player Mark", ("Display a green targeting icon above the player.", "Determines if a green targeting icon is displayed above the player character.") },
            { "Targeting", ("Display a red targeting icon above hostile monsters.", "Determines if a red targeting icon is displayed above hostile monsters.") },
            { "Show Pets", ("Show pet icons at the top of the game screen.", "Determines if the game shows pet icons in the top of the game screen (under the game status bar).") },
            { "Pet Rows", ("Number of allowed pet icon rows at the top of the screen.", "Determines how many rows of pet icons are allowed in the top of the screen.") },
            { "Orbs", ("Show health and mana orbs in the top left corner.", "Determines if health and mana orbs are shown in the top left corner of the screen.") },
            { "Show Max Hit Points", ("Show maximum HP under current HP in the health orb.", "Determines if maximum hit points are shown under the current hit points in the health orb.") },
            { "Show Max Mana", ("Show maximum mana under current mana in the mana orb.", "Determines if maximum mana is shown under the current mana in the mana orb.") },
            { "Messages", ("Number of messages shown in the bottom left corner.", "Determines the number of messages shown in the bottom left corner of the screen.") },
            { "Show All", ("Toggle button for showing all messages.", "Toggle for showing all messages. The same as tapping the message area in the game screen.") },
            { "Walk Arrows", ("Show walk arrows when Travel Mode is disabled.", "Determines if there are walk arrows when Travel Mode is disabled.") },
            { "Default Auto-Center", ("Enable the Auto-Center button by default.", "Determines if the Auto-Center button in the game screen is enabled by default.") },
            { "Show Keyboard Shortcuts", ("Display keyboard shortcuts in menus.", "Determines if keyboard shortcuts are shown in menus.") },
            { "Lighter Unlit Areas", ("Make unlit map areas appear lighter.", "**Off:** Unlit areas are darker.\n**On:** Unlit areas are lighter.") },
            { "Colored X-Ray Vision", ("Tint areas seen exclusively with X-ray vision.", "**Off:** Areas seen in X-ray vision and normal vision are colored in the same way.\n**On:** Areas seen exclusively with X-ray vision have a tinting color.") },
            { "Draw Wall Ends", ("Draw wall end graphics. Disable to save CPU.", "Determines if the game draws wall end graphics. Can be disabled to save processor time.") },
            { "Breathing Animations", ("Show breathing animations for creatures.", "Determines if the game shows the breathing animations of various creatures.") },
            { "Item Twinkles", ("Make small items you have not examined twinkle now and then.", "**Off:** Items never twinkle.\n**On:** Wands, rings, amulets, gems, coins, items of gold, platinum, orichalcum, mithril, adamantium or crystal, and exceptional, mythic or elementally enchanted items always twinkle now and then, less often once you have seen them up close. Weapons twinkle only when they are one of those. Keys, candles and other small items you have not examined twinkle a few times each.") },
            { "Empty Wish is Nothing", ("Receive nothing on blank wish to preserve wishless conduct.", "**Off:** A random item is received if the wish is left blank.\n**On:** Nothing is received. Keep on to preserve wishless conduct.") },
            { "Character Click Action", ("Clicking the player performs a context-appropriate action.", "Binds clicking or tapping on the player character to execute an action appropriate to the location (e.g., descending stairs or resting). Mirrors the `self_click_action` option." + SaveFileSettingNote) },
            { "OK on Double Click", ("Double-clicking a menu item also presses OK.", "Double-clicking a menu item also presses OK button automatically in menus.") },
            { "Get Position Arrows", ("Select locations using a cursor instead of tapping.", "When asked to select a location, the location is selected by moving around a tile-based game cursor using arrow icons or keyboard, rather than clicking a location on the map. Looking at the map follows Look Arrows instead.") },
            { "Look Arrows", ("Look at the map with arrows instead of picking a square at once.", "**On:** When you look at the map, travel mode turns off for the prompt, so with Walk Arrows on, the arrows move the cursor one square at a time and the message line describes each square; the middle picks it. Useful on touch screens, where a tap would pick at once.\n**Off:** A click or tap picks the square to describe, and the prompt comes back for the next one. On the desktop versions, with Hover in Get Position on, moving the pointer moves the cursor and describes each square.") },
            { "Hover in Get Position", ("Move the location cursor by hovering the mouse.", "**On:** In every location prompt without arrows, moving the mouse or a hovering pen moves the cursor, and a click or tap picks the square under it. Over the game's buttons, orbs and status bar the cursor stays where it is. A prompt that uses arrows (Get Position Arrows, Look Arrows) is moved with the arrows instead. Hovering works on the desktop versions; elsewhere the cursor moves with keys, the controller or the arrows.\n**Off:** Hovering does not move the cursor. While aiming an area spell or scroll, the first click or tap moves the cursor and its preview, and a click or tap on the cursor's square casts; holding does nothing.") },
            { "Auto-Dig", ("Automatically dig solid rock if wielding a digging tool.", "Automatically attempts to dig through solid rock or walls when moving into, clicking, or tapping them if wielding a suitable digging tool (like a pick-axe or mattock). Mirrors the `autodig` option." + SaveFileSettingNote) },
            { "Ignore Stopping", ("Prevent pathfinding from stopping on items or doors.", "Prevents automated pathfinding travel from stopping when your character passes over items, closed doors, or engravings. Mirrors the `ignore_stopping` option." + SaveFileSettingNote) },
            { "Right Mouse Button", ("Configure the command for right mouse click.", "Configures the game command bound to a right mouse button click. The default \"by role\" setting triggers role-specific default actions. Mirrors the `right_click_command` option." + SaveFileSettingNote) },
            { "Middle Mouse Button", ("Configure the command for middle mouse click.", "Configures the game command bound to a middle mouse button click. The default \"by role\" setting triggers role-specific default actions. Mirrors the `middle_click_command` option." + SaveFileSettingNote) },
            { "Quick Engrave Text", ("Default text used for the quick engrave command.", "The default text written when using the quick engrave command. Mirrors the `engrave_quicktext` option.") },
            { "Quick Engrave Style", ("Tool choice method for the quick engrave command.", "Selects which engraving method or tool is automatically chosen when executing the quick engrave command: ask every time, always use finger, or use last item. Mirrors the `engrave_quickstyle` option.") },
            { "Master", ("Adjust the volume of all sounds and music.", "Changes the volume of all sounds and music.") },
            { "Music", ("Adjust the volume of music.", "Changes the volume of music.") },
            { "Ambient", ("Adjust the volume of ambient sounds.", "Changes the volume of ambient sounds.") },
            { "Dialogue", ("Adjust the volume of voice overs.", "Changes the volume of voice overs.") },
            { "Effects", ("Adjust the volume of sound effects.", "Changes the volume of sound effects.") },
            { "Interface", ("Adjust the volume of interface sounds.", "Changes the volume of interface sounds, such as button clicks.") },
            { "Post Game Progress", ("Post journey event updates to a Discord channel.", "Posts updates of new events of your journey to a selected channel on a Discord Server.") },
            { "Webhook Link", ("Discord webhook link for posting game progress.", "Specifies the webhook link to the channel on a Discord server where your game progress is posted.") },
            { "Post Diagnostic Data", ("Send anonymous crash logs and diagnostics to developers.", "Enables posting of anonymous game diagnostics and crash logs to the developer server.") },
            { "Account", ("Set the GnollHack Server web address.", "Enables you to access and specify the GnollHack Server web address.") },
            { "User Name", ("Your GnollHack server username.", "Your user name on the GnollHack server.") },
            { "Password", ("Your GnollHack server password.", "Your password on the GnollHack server.") },
            { "Use Release Account", ("Use the live server instead of the test server.", "**Off:** The game connects to the test GnollHack Server.\n**On:** The game connects to the live GnollHack Server with your release account.") },
            { "Post Top Scores", ("Upload your final score to the GnollHack Server.", "Posts your score to the GnollHack Server when your game has ended.") },
            { "Share Bones Files", ("Upload bones files and encounter other players' ghosts.", "Posts bones files to the server, and allows you to encounter other players' dead characters' ghosts (if Allow Ghost Levels is on).") },
            { "Use Blacklist", ("Use blacklist or whitelist for blocking bones files.", "Determines whether to use blacklist or whitelist in blocking unwanted users' bones files.") },
            { "Whitelist", ("List of allowed users for bones files.", "List of allowed user names on the GnollHack server for bones files. Shown when **Use Blacklist** is off. Leave empty to allow all users.") },
            { "Blacklist", ("List of blocked users for bones files.", "List of blocked user names on the GnollHack server for bones files. Shown when **Use Blacklist** is on. Leave empty to block no users.") },
            { "Save File Tracking", ("Track save files via the GnollHack Server.", "Determines whether the save files are tracked by the GnollHack Server.") },
            { "Record Game", ("Record a replay of your game.", "Determines whether the game records a replay of your game.") },
            { "Show Recording", ("Show a red dot indicating game recording is active.", "Determines whether a red dot appears on the status bar to indicate that game recording is on.") },
            { "Auto-Upload to Cloud", ("Automatically upload replays to cloud storage.", "Determines whether the saved replay is automatically uploaded to cloud storage. Needs a GnollHack account under Server Posting, or a custom Cloud Storage.") },
            { "Cloud Storage", ("Custom Azure connection string for uploading replays.", "Specifies a custom Azure cloud storage connection string to upload replays to.") },
            { "Developer Mode", ("Enable Wizard Mode and options file editing.", "Activates Developer Mode, which enables [[Wizard Mode]] and editing the options file.") },
            { "Debug Logging", ("Write debug info to the app log.", "Debug information is written in the app log.") },
            { "Low-Level Logging", ("Extensive logging of low-level events (can clog log).", "Extensive logging of various low-level events. Can clog the app log quickly.") },
            { "Screen Logging", ("Print log messages directly on the game screen.", "Toggles printing of log messages directly on the game screen.") },
            { "Frame Time Profiler", ("Gather frame time data to investigate stuttering.", "Gathers the data on frame times to e.g. investigate stuttering.") },
            { "Debug Post Channel", ("Alternative channel for debug progress posting.", "Use an alternative post channel instead of the one specified under Post Game Progress.") },
            { "Show Memory", ("Show managed memory usage on the game screen.", "Shows the current managed memory usage on the game screen.") },
            { "Low Disk Space Warning", ("Warn if free disk space is under 5 GB to protect saves.", "Displays a warning if free disk space is low (less than 5 GB) to prevent save game corruption.") },
            { "Crash Info Warnings", ("Tell you at startup if Android closed GnollHack for lack of memory.", "Shows a notice when GnollHack starts if Android closed it during the previous session because the device ran out of memory, with advice on freeing memory. Not shown on the first start after an update or a fresh install.") },
            { "Alternative Layer Drawing", ("(Legacy) Draw the map tile by tile instead of layer by layer.", "*(Legacy)* **Off:** The map is drawn one layer at a time across all tiles.\n**On:** Each tile is drawn through all of its layers before moving on to the next tile. Hidden in release builds unless it is already turned on.") },
            { "Load Sound Banks", ("Load sound banks. Disable to save memory (mutes game).", "Determines if the sound banks are loaded. Can be disabled to save memory, but the game will have no sounds.") },
            { "Streaming Banks to Memory", ("Load streamed sounds to memory (uses more memory).", "**Off:** Streamed from their default location (or to disk).\n**On:** Read to memory and streamed from there (uses more memory).") },
            { "Streaming Banks to Disk", ("Copy streamed sounds to storage (uses more storage).", "**Off:** Streamed from their default location (or to memory).\n**On:** Copied to the storage and streamed from there (uses more storage space).") },
            { "Longer Message History", ("Show 16,384 previous messages with search. Heavy on CPU.", "Shows 16,384 last messages instead of 250, and adds a search bar. Switches off automatically for performance reasons upon adding new messages or restarting.") },
            { "Hide Message History", ("Hide latest messages completely (good for screenshots).", "The game will not show latest messages at all. Useful for taking cleaner screenshots.") },
            { "Use Single Dumplog", ("Directly open dumplog based on HTML setting.", "**Off:** The game asks whether to open plain text or HTML dumplog.\n**On:** Opens the dumplog based on the **Use HTML Dumplog** setting.") },
            { "Use HTML Dumplog", ("Choose plain text or HTML for single dumplogs.", "If **Use Single Dumplog** is **On**, determines if the dumplog is plain text (**Off**) or HTML (**On**).") },
            { "GZip Replay Compression", ("Compress game replays using GZip instead of Zip.", "**Off:** Zip format is used.\n**On:** GZip format is used.") },
            { "Platform Render Loop", ("Use platform-specific render loop linked to refresh rate.", "**Off:** UI framework specific animation system is used.\n**On:** Platform-specific render loop linking to display refresh rate is used.") },
            { "Runtime GL Effects", ("(Experimental) Enable runtime GL shaders on the map.", "*(Experimental)* Enables runtime GL shaders for advanced visual effects on the map.") },
            { "GL Only on Map", ("Use GL rendering on map only, CPU for other pages.", "**Off:** Skia GL rendering is used on map, menus, and more commands page.\n**On:** Skia GL rendering is used only on map. Other pages use CPU-based rendering.") },
            { "Mipmapping on Map", ("Toggle mipmapping for map rendering (mostly obsolete).", "Toggles whether mipmapping is used in map rendering. Mostly obsolete.") },
            { "Adjust Rectangles", ("Adjust tile rectangles to fix rendering artifacts.", "Toggles whether the game adjusts tile rectangles to prevent Skia from drawing non-existing lines between tiles.") },
            { "Fix Filtering", ("Adjust texture coords to prevent graphics filtering bugs.", "Adjusts texture coordinates to prevent graphics filtering artifacts on some devices.") },
            { "Tile Batching", ("Draw floor tiles in one batched call.", "**Off:** Every floor and carpet tile is drawn with its own draw call.\n**On:** Such tiles are collected and drawn in a single batched call, which saves processor time.") },
            { "Text Caching", ("Cache shaped text to reduce garbage collection pauses.", "**Off:** Text is reshaped on every frame.\n**On:** Shaped text is cached and reused, which reduces memory allocation and makes garbage collection pauses less frequent, at the cost of some extra memory.") },
            { "Direct GL Draw", ("Draw the map on its own GPU surface. Applies to the next game.", "**On:** The map is drawn on its own display surface, which the system composites directly. This is usually smoother.\n**Off:** The map is drawn into a texture that is composited with the rest of the game screen. Try this if the map flickers, stays black, or shows graphical glitches.\nCannot be changed during a game; takes effect when the next game or replay starts.") },
#if GNH_AVALONIA && MACOS
            { "Metal Rendering", ("Draw with Metal instead of OpenGL. Applies after a restart.", "**Off:** The game window is drawn with OpenGL, which Apple has deprecated but which still works.\n**On:** The game window is drawn with Metal, Apple's current graphics interface.\nTakes effect when GnollHack is started next time.") },
#else
            { "Metal Rendering", ("Draw with Metal instead of OpenGL ES. Applies to the next game.", "**Off:** The game is drawn with OpenGL ES, which Apple has deprecated but which still works.\n**On:** The game is drawn with Metal, Apple's current graphics interface. iOS limits how much memory a Metal app may use, so the largest GPU cache sizes are not offered with Metal.\nCannot be changed during a game; takes effect when the next game or replay starts.") },
#endif
            { "Disable Windows Key", ("Prevent Windows key from opening Start menu in-game.", "Prevents the Windows key from opening the Start menu, to avoid accidental focus loss during gameplay.") },
            { "Allow Option Keys", ("Type the characters your keyboard layout puts on Option keys.", "**Off:** Option works as Alt: Option and a key is that key's Alt command, such as Option+P for #pray.\n**On:** Option and a key types the character your keyboard layout puts there when it is a regular character, such as @ on Option+2 in Finnish or Option+L in German. Other Option combinations remain Alt commands.\nText fields always accept the characters Option types.") },
            { "Application Menu Entry", ("Show GnollHack in your desktop's application menu.", "**On:** GnollHack has an entry with its icon in your desktop's application menu, which starts this AppImage file. If you move the AppImage, the entry follows it the next time you start the game from the new place.\n**Off:** The entry and its icon are removed. Other menu entries are not affected.\nShown only when GnollHack runs from an AppImage. The switch is disabled when an AppImage manager, such as Gear Lever or AppImageLauncher, already has an entry for this file; the entry is then left to that tool.") },
            { "Key Bindings", ("Change the game's keys on a drawn keyboard.", "Opens the Key Bindings screen, where you can give game commands, movement and interface actions keys of your own, apply presets such as WASD, save your own presets, and undo or reset your changes. Key bindings in your options file are shown there, and a key you change there overrides them; the options file itself is edited with Options on the main menu. The blue text shows the preset in use, or Custom when you use a preset of your own or have changed keys. Changes that a running game cannot take at once take effect when you next start or load a game.") },
            { "Default Vi-Keys", ("Use vi-keys (hjklyubn) as default for movement.", "**Off**: The default setting for the `number_pad` option is `2` (numbers for movement).\n**On**: The default setting is `0` (vi-keys for movement).") },
            { "On Switching Apps", ("Save game or create checkpoint when switching apps.", "**Save Game**: The game is automatically saved and restored when the player returns. Menus close.\n**Checkpoint**: The game creates a checkpoint and doesn't close menus, but recovers to checkpoint if terminated.") },
            { "Map GPU Cache", ("Cache size for Skia GPU map rendering.", "Determines the cache size for Skia GPU rendering for the map. Large numbers can lead to out of memory.") },
            { "Menu GPU Cache", ("Cache size for Skia GPU menu rendering.", "Determines the cache size for Skia GPU rendering for the menu and more commands pages.") },
            { "Send Game Context", ("Auto-send game state when opening Gnoll Overseer.", "When enabled (default), opening Gnoll Overseer from the game menu automatically sends the current game snapshot and message history. When disabled, no such data is sent.") },
            { "Use Local Address", ("Run Gnoll Overseer server at a local IP address.", "Enables the Gnoll Overseer to run at a local IP address.") },
            { "Local Address", ("Local IP address for the Gnoll Overseer server.", "Local IP address where Gnoll Overseer server can be found.") },
            { "Client Data Access", ("Let Gnoll Overseer request full message history.", "When enabled (default), the Gnoll Overseer can request additional data from your game client, such as full message history. This data is sent to your AI provider for processing.") },
            { "Game Actions", ("Let Gnoll Overseer suggest and perform in-game actions.", "When enabled, the Gnoll Overseer can suggest and perform in-game actions on your behalf. All actions require your confirmation. (Unavailable in this version.)") },
            { "Data Consent", ("Manage AI data processing consent.", "Shows whether you have accepted the AI data processing disclosure. Press Revoke to withdraw your consent; the disclosure will appear again the next time you open Overseer.") },
            { "Use Controller", ("Play with a game controller.", "Play with a game controller or the Steam Deck's built-in controls.\n**Off:** The game ignores the controller, and the keys F2 to F5 act as ordinary keys.") },
            { "Hide Command Bar", ("Hide the command bar while playing with the controller.", "**On:** The command bar and the menus' OK and Cancel buttons are hidden while you play with the controller. A touch outside the visible buttons, the mouse, a key or disconnecting the controller brings them back.\n**Off:** They stay, the controller hints show above the bar and can cover the lowest messages, and Settings also shows Bar Commands.") },
            { "Hide Stone Buttons", ("Hide the top-right buttons while playing with the controller.", "**On:** The stone buttons in the top-right corner of the game screen, such as Menu, Cancel and Minimap, are hidden while you play with the controller. A touch outside the visible buttons, the mouse, a key or disconnecting the controller brings them back.\n**Off:** They stay.") },
            { "Move Left Buttons", ("On a landscape screen, move the buttons below the orbs to the top-right corner.", "This affects only a landscape screen, while you play with the controller, and needs Hide Stone Buttons.\n**On:** The buttons below the health and mana orbs (Monster, Polearm, Effects, Wield Last and Skills) move to the top-right corner, where the hidden stone buttons were, so that they do not cover the messages. At most four of them show there.\n**Off:** They stay below the orbs. On a portrait screen they always do.") },
            { "Hint Size", ("Size of the controller hints.", "The size of the controller button hints: the strip at the bottom of the game screen, the hints in the Wiki, Overseer and file dialogs, and the hints below radial menus. Menus, text windows and messages also follow Menu and Text Size; the rest of the game's text follows Screen Scale.") },
            { "Play Style", ("Directional or Traditional: how the controller moves and attacks.", "**Traditional:** The left stick moves, and A does what is possible on your square, or opens the commands when nothing is. With L1 and R1 held, A shows what you can do on your square.\n**Directional:** You face the way you last moved, and a marker shows it. A attacks the square in front of you, or talks to a peaceful creature there. Walking toward a creature you can see turns you to face it instead of attacking it; walking toward a peaceful one again moves it out of your way, and your pets swap places with you as usual. Holding B and pressing A waits a turn, and keeping both held keeps waiting. Holding B and pressing Y shows or hides the message history. Holding X and tilting turns you without taking a turn; with X held, the D-pad faces its direction, two buttons together a diagonal, and with R1 also held its Left and Right rotate the facing through the eight directions, yourself, up and down, and its Up and Down face upward and downward; L1 faces the next creature beside you, L3 faces yourself, and View shows or hides a line ahead. Every command that asks for a direction goes the way you face. Holding B and tilting runs, and holding R1 moves, or with X turns, only diagonally, with arrows around you showing the four directions. Tapping L1 fires, tapping X does what is possible on your square or opens the commands, tapping B opens the inventory, and Y picks up. With R1 held, tapping B shows your equipment. View toggles the minimap, and R1 + View the alternative zoom. With L1 held, A opens the commands, B searches, X repeats the last command in the direction it had, and Y picks up and stashes; with L1 and R1 held, A shows what you can do on your square, B searches 20 times, X rests, and Y waits a turn. Aim and Confirm is not used.") },
            { "Grid While Turning", ("Show the map's grid while you hold X to turn.", "**On:** While you hold X to turn in the Directional play style, the map shows its grid, which helps you line up a direction and count squares. Grid Opacity sets how strong the grid is.\n**Off:** The grid shows only when Grid is on.\nThe grid is not drawn in ASCII graphics.") },
            { "Aim and Confirm", ("Aim with the left stick, then move with A.", "**On:** Tilting the left stick points a gold chevron at the square next to you in that direction without moving, and tints a hostile monster there red. A moves there, and holding A keeps moving. R1 + A, or L3 and then A, runs. With the stick centered, A works as usual, and the D-pad still moves at once.\n**Off:** The left stick moves as soon as you tilt it.") },
            { "Initial Spells to Favorites", ("Starting spells become favorites.", "**On:** A new character's starting spells go to Favorites, which is listed first in the spell menus and is the first tab of the controller's Cast radial.\n**Off:** A new character starts with no favorites; the starting spells are only in Known Spells.\nApplies when a new character is created. A saved game keeps its Favorites.") },
            { "New Spells to Favorites", ("Learned spells become favorites.", "**On:** A spell you learn goes to the first empty slot of Favorites, which is listed first in the spell menus and is the first tab of the controller's Cast radial. A message tells you so.\n**Off:** New spells appear only in Known Spells, and you add them to Favorites yourself.") },
            { "Back Grip L4", GamepadGripDescription("L4", "F2") },
            { "Back Grip L5", GamepadGripDescription("L5", "F3") },
            { "Back Grip R4", GamepadGripDescription("R4", "F4") },
            { "Back Grip R5", GamepadGripDescription("R5", "F5") },
            { "R2 Action", ("What R2 does when pressed alone.", "The command R2 runs when pressed alone. If the command asks for a direction, it goes the way you face in the Directional play style; in the Traditional one, keep R2 held to choose it in a radial, and release R2 to confirm. After a menu or a release, the same radial stays until you confirm with A. By Role picks the command from your character's role: Cast Quick for Healers, Monks, Priests and Wizards, or Cast while no quick spell is set; Polearm for Knights; and Fire for the others. L1 + R2 runs a second command, set in L1 + R2 Action.") },
            { "L2 Action", ("What L2 does when pressed alone.", "The command L2 runs when pressed alone. If the command asks for a direction, it goes the way you face in the Directional play style; in the Traditional one, keep L2 held to choose it in a radial, and release L2 to confirm. After a menu or a release, the same radial stays until you confirm with A. By Role picks the command from your character's role: Cast Quick for Healers, Monks, Priests and Wizards, or Cast while no quick spell is set; Polearm for Knights; and Fire for the others. R1 + L2 runs a second command, set in R1 + L2 Action.") },
            { "L1 + R2 Action", ("What R2 does while L1 is held.", "The command R2 runs while you hold L1, by default Cast, which opens your spell list. If the command asks for a direction, it goes the way you face in the Directional play style; in the Traditional one, keep R2 held to choose it in a radial, and release R2 to confirm. By Role picks the command from your character's role: Cast for Healers, Monks, Priests and Wizards, whose R2 casts their quick spell; and Throw for the others.") },
            { "R1 + L2 Action", ("What L2 does while R1 is held.", "The command L2 runs while you hold R1, by default Throw. If the command asks for a direction, it goes the way you face in the Directional play style; in the Traditional one, keep L2 held to choose it in a radial, and release L2 to confirm. By Role picks Cast for Healers, Monks, Priests and Wizards, and Throw for the others.") },
            { "Right Quick 1", GamepadQuickSlotDescription("Right Quick", 1, "holding L1 and pressing R1") },
            { "Right Quick 2", GamepadQuickSlotDescription("Right Quick", 2, "holding L1 and pressing R1") },
            { "Right Quick 3", GamepadQuickSlotDescription("Right Quick", 3, "holding L1 and pressing R1") },
            { "Right Quick 4", GamepadQuickSlotDescription("Right Quick", 4, "holding L1 and pressing R1") },
            { "Right Quick 5", GamepadQuickSlotDescription("Right Quick", 5, "holding L1 and pressing R1") },
            { "Right Quick 6", GamepadQuickSlotDescription("Right Quick", 6, "holding L1 and pressing R1") },
            { "Right Quick 7", GamepadQuickSlotDescription("Right Quick", 7, "holding L1 and pressing R1") },
            { "Right Quick 8", GamepadQuickSlotDescription("Right Quick", 8, "holding L1 and pressing R1") },
            { "Left Quick 1", GamepadQuickSlotDescription("Left Quick", 1, "holding R1 and pressing L1") },
            { "Left Quick 2", GamepadQuickSlotDescription("Left Quick", 2, "holding R1 and pressing L1") },
            { "Left Quick 3", GamepadQuickSlotDescription("Left Quick", 3, "holding R1 and pressing L1") },
            { "Left Quick 4", GamepadQuickSlotDescription("Left Quick", 4, "holding R1 and pressing L1") },
            { "Left Quick 5", GamepadQuickSlotDescription("Left Quick", 5, "holding R1 and pressing L1") },
            { "Left Quick 6", GamepadQuickSlotDescription("Left Quick", 6, "holding R1 and pressing L1") },
            { "Left Quick 7", GamepadQuickSlotDescription("Left Quick", 7, "holding R1 and pressing L1") },
            { "Left Quick 8", GamepadQuickSlotDescription("Left Quick", 8, "holding R1 and pressing L1") },
        };

        private static (string Tooltip, string Description) GamepadGripDescription(string grip, string key)
        {
            return ("The command of the " + grip + " back grip.",
                "The command the " + grip + " back grip runs. The back grips need the GnollHack Steam Deck layout, or " + grip + " bound to the key " + key + ". To prevent accidental presses, a grip does nothing while you hold L1 or R1, or B in the Directional play style.");
        }

        /* opener is how the radial opens, as a phrase after "by" */
        private static (string Tooltip, string Description) GamepadQuickSlotDescription(string radial, int slot, string opener)
        {
            return ("Action " + slot + " of the " + radial + " radial.",
                "An action in the " + radial + " radial, which you open during a game by " + opener + ". It runs when you choose it. If it asks for a direction, it goes the way you face in the Directional play style, and the direction radial opens in the Traditional one.");
        }

        public SettingsPage(GameMenuPage gameMenuPage, MainPage mainPage)
        {
            _mainPage = mainPage;

            InitializeComponent();
            PostXlogUserNameEntry.TextChanged += PostXlogCredentialEntry_TextChanged;
            PostXlogPasswordEntry.TextChanged += PostXlogCredentialEntry_TextChanged;
//#if GNH_MAUI
//            SafeAreaEdges = SafeAreaEdges.All;
//#else
//            On<iOS>().SetUseSafeArea(true);
//#endif
            //UIUtils.AdjustRootLayout(RootGrid);
            //UIUtils.SetPageThemeOnHandler(this, GHApp.DarkMode);
            //UIUtils.SetViewCursorOnHandler(RootGrid, GameCursorType.Normal);
            UIUtils.SetViewCursorOnHandler(TournamentLabel, GameCursorType.Info);
            UIUtils.SetViewCursorOnHandler(RecordLabel, GameCursorType.Info);
            UIUtils.SetViewCursorOnHandler(GZipLabel, GameCursorType.Info);

            _gameMenuPage = gameMenuPage;
            if (_gameMenuPage != null)
                _gamePage = _gameMenuPage._gamePage;
            else
                _gamePage = null;

            bool isDarkMode = GHApp.DarkMode;
            lblHeader.TextColor = isDarkMode ? GHColors.White : GHColors.Black;
            SetTournamentModeLabelColors(GHApp.TournamentMode);
            SetChildrenDarkModeTextColor(RootLayout, isDarkMode);
            if (isDarkMode)
            {
                PopupFrame.BackgroundColor = GHColors.MsgBoxDarkModeBkgColor;
                PickerListFrame.BackgroundColor = GHColors.MsgBoxDarkModeBkgColor;
            }
            TextFrame.BackgroundColor = GetTextFrameBackgroundColor(isDarkMode);

            RefreshRatePicker.ItemsSource = BuildMapRefreshRateItems(GetMapFpsListRefreshRate(), GHApp.UsePlatformRenderLoop);

            PrimaryGPUCachePicker.ItemsSource = GHApp.GetGPUCacheSizeList(false);
            SecondaryGPUCachePicker.ItemsSource = GHApp.GetGPUCacheSizeList(true);

            List<MouseCommandItem> mouseCommandItems = new List<MouseCommandItem>();
            mouseCommandItems.AddRange(GHApp.MouseCommandItems);

            if(_gamePage == null)
            {
                mouseCommandItems.Add(new MouseCommandItem("By Role", (int)NhGetPosMods.DefClickRole));
            }

            RightMousePicker.ItemsSource = mouseCommandItems;
            MiddleMousePicker.ItemsSource = mouseCommandItems;

            EngraveQuickEntry.MaxLength = GHConstants.MaxEngraveQuickTextLength;

            ScreenScalePicker.ItemsSource = GHApp.ScreenScaleItems;
            MenuTextSizePicker.ItemsSource = GHApp.MenuTextSizeScaleItems;
            GamepadHintSizePicker.ItemsSource = GHApp.GamepadHintScaleItems;
            GamepadControlStylePicker.ItemsSource = GHApp.GamepadControlStyleItems;
            ScreenResolutionPicker.ItemsSource = GHApp.ScreenResolutionItems;
            if (!GHApp.IsWindows && !GHApp.IsWindowsAvalonia)
            {
                ScreenResolutionGrid.IsVisible = false;
            }
            if (!GHApp.IsPlatformRenderLoopAvailable)
            {
                PlatformRenderLoopGrid.IsVisible = false;
            }
            if (!GHApp.IsGPUAvailable || !GHConstants.EnableExperimentalFeatures)
            {
                RuntimeEffectsGrid.IsVisible = false;
            }
            if (!GHApp.IsTileBatchingAvailable)
            {
                TileBatchingGrid.IsVisible = false;
            }
            if (!GHApp.IsSurfaceViewAvailable)
            {
                SurfaceViewGrid.IsVisible = false;
            }
            if (!GHApp.IsMetalAvailable && !GHApp.IsMetalRenderingStartupSetting)
            {
                MetalGrid.IsVisible = false;
            }
            /* Game Actions is not available yet */
            OverseerGameActionsGrid.IsVisible = false;
#if GNH_AVALONIA && LINUX
            /* Shows whether the AppImage's menu entry exists; an entry made by an AppImage manager is left to it */
            if (GnollHackM.GHAvaloniaDesktopEntry.IsAvailable)
            {
                _settingApplicationMenuEntrySwitch = true;
                ApplicationMenuEntrySwitch.IsToggled = GnollHackM.GHAvaloniaDesktopEntry.IsInstalled;
                _settingApplicationMenuEntrySwitch = false;
                if (!ApplicationMenuEntrySwitch.IsToggled && GnollHackM.GHAvaloniaDesktopEntry.IsManagedElsewhere)
                    ApplicationMenuEntrySwitch.IsEnabled = false;
                ApplicationMenuEntryGrid.IsVisible = true;
            }
#endif


            SimpleCommandBarButton1Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            SimpleCommandBarButton2Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            SimpleCommandBarButton3Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            SimpleCommandBarButton4Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            SimpleCommandBarButton5Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            SimpleCommandBarButton6Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            SimpleCommandBarButton1Picker.ItemDisplayBinding = new Binding("Name");
            SimpleCommandBarButton2Picker.ItemDisplayBinding = new Binding("Name");
            SimpleCommandBarButton3Picker.ItemDisplayBinding = new Binding("Name");
            SimpleCommandBarButton4Picker.ItemDisplayBinding = new Binding("Name");
            SimpleCommandBarButton5Picker.ItemDisplayBinding = new Binding("Name");
            SimpleCommandBarButton6Picker.ItemDisplayBinding = new Binding("Name");

            FullCommandBarButton1Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton2Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton3Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton4Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton5Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton6Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton7Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton8Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton9Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton10Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton11Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton12Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton13Picker.ItemsSource = GHApp.SelectableShortcutButtons;
            FullCommandBarButton1Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton2Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton3Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton4Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton5Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton6Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton7Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton8Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton9Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton10Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton11Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton12Picker.ItemDisplayBinding = new Binding("Name");
            FullCommandBarButton13Picker.ItemDisplayBinding = new Binding("Name");

            foreach (Picker gripPicker in GamepadGripPickers)
            {
                gripPicker.ItemsSource = GHApp.GamepadGripCommandItems;
                gripPicker.ItemDisplayBinding = new Binding("Name");
            }
            foreach (Picker triggerPicker in GamepadTriggerPickers)
            {
                triggerPicker.ItemsSource = GHApp.GamepadTriggerCommandItems;
                triggerPicker.ItemDisplayBinding = new Binding("Name");
            }
            foreach (Picker secondaryPicker in GamepadTriggerSecondaryPickers)
            {
                secondaryPicker.ItemsSource = GHApp.GamepadTriggerCommandItems;
                secondaryPicker.ItemDisplayBinding = new Binding("Name");
            }
            foreach (Picker[] slotPickers in GamepadTriggerSlotPickers)
            {
                foreach (Picker slotPicker in slotPickers)
                {
                    slotPicker.ItemsSource = GHApp.GamepadGripCommandItems;
                    slotPicker.ItemDisplayBinding = new Binding("Name");
                }
            }

            EngraveQuickTextValidationExpression = new Regex(@"^[\x20-\x7E]{0," + GHConstants.MaxEngraveQuickTextLength + "}$");
            XlogUserNameValidationExpression = new Regex(@"^[A-Za-z0-9_]{1," + GHConstants.MaxXlogUserNameLength + "}$");
            BonesAllowedUsersValidationExpression = new Regex(@"^([A-Za-z0-9_]*[ \,]+)*([A-Za-z0-9_]*)?$");

            SetInitialValues();

            ClassicStatusBarSwitch_Toggled(null, new ToggledEventArgs(ClassicStatusBarSwitch.IsToggled));
            AllowBonesSwitch_Toggled(null, new ToggledEventArgs(AllowBonesSwitch.IsToggled));
            BonesListSwitch_Toggled(null, new ToggledEventArgs(BonesListSwitch.IsToggled));
            OverseerLocalAddressSwitch_Toggled(null, new ToggledEventArgs(OverseerLocalAddressSwitch.IsToggled));
            if (SaveFileTrackingGrid.IsVisible && !SaveFileTrackingSwitch.IsToggled)
                UpdateServerPostingEnabled(SaveFileTrackingSwitch.IsToggled);

            if (!GHApp.RecommendedSettingsChecked)
            {
                GHApp.RecommendedSettingsChecked = true;
                Preferences.Set("RecommendedSettingsChecked", true);
                if (!GHApp.PostingXlogEntries || string.IsNullOrWhiteSpace(GHApp.XlogUserName))
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Recommended Settings";
                    PopupLabel.Text = "It is recommended that you set up a GnollHack Account and turn on Post Top Scores and Share Bones Files to enjoy the full GnollHack experience. These settings are found under the Server Posting section.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
            }

#if GNH_MAUI && ANDROID
            // WORKAROUND(WA-MAUI-0015): ScrollView misbehaves with enabled entries when Settings opens on Android
            /* Workaround for ScrollView bug in .NET MAUI 9.0 GA */
            PostXlogUserNameEntry.IsEnabled = false;
            PostXlogPasswordEntry.IsEnabled = false;
            IDispatcherTimer timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(0.5);
            timer.IsRepeating = false;
            timer.Tick += (s, e) => 
            {
                PostXlogUserNameEntry.IsEnabled = true;
                PostXlogPasswordEntry.IsEnabled = true;
            };
            timer.Start();
#endif
            SetupSettingLabels(RootLayout);
            _isManualTogglingEnabled = true;
            InitializeGamepadNavigation();
            /* Last, after SetupSettingLabels and the gamepad rows have read the XAML font sizes */
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(lblHeader, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
                /* Sized from the Gamepad Hint Size setting */
                scaler.Skip(SettingsHintCanvas);
                scaler.Skip(PickerListHintCanvas);
                /* Sized by the radial's own settings */
                scaler.Skip(PickerRadialCanvas);
                /* Set while a message shows */
                scaler.Keep(PopupFrame, GHScaledParts.Padding);
                /* Sized by OpenPickerList */
                scaler.Keep(PickerListScrollView, GHScaledParts.Size);
                /* The picker list's rows, built when it opens */
                scaler.Follow(PickerListLayout, GHScaledParts.All);
                scaler.RequireFitWidth(TextPopupWidth);
            });
            ScreenScalePicker.SelectedIndexChanged += ScreenScalePicker_SelectedIndexChanged;
            GamepadHintSizePicker.SelectedIndexChanged += GamepadHintSizePicker_SelectedIndexChanged;
        }

        /* Applies a picked Hint Size to this page's hints at once; the setting is saved, and the other pages follow,
           when Settings closes */
        private void GamepadHintSizePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!_isManualTogglingEnabled)
                return;
            ScreenScaleItem item = GamepadHintSizePicker.SelectedItem as ScreenScaleItem;
            if (item == null)
                return;
            GHApp.GamepadHintScale = item.Value;
            RefreshSettingsHintStrip();
            if (SettingsHintCanvas.IsVisible)
                SettingsHintCanvas.InvalidateSurface();
            if (PickerListGrid.IsVisible)
                RefreshPickerListHints();
        }

        /* Applies a picked Screen Scale to this page at once; the setting is saved, and the other pages follow, when
           Settings closes */
        private void ScreenScalePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!_isManualTogglingEnabled)
                return;
            ScreenScaleItem item = ScreenScalePicker.SelectedItem as ScreenScaleItem;
            if (item == null)
                return;
            GHApp.CustomScreenScale = item.Value;
            UpdateScreenScale();
        }

        /* The text popup's 360 DIP OK and Cancel grid with its frame's padding, in SettingsPage.xaml */
        private const double TextPopupWidth = 400.0;

        private void SetupSettingLabels(object container)
        {
            if (container == null) return;
            
            System.Collections.IEnumerable children = null;
#if GNH_MAUI
            if (container is Microsoft.Maui.Controls.Layout layout)
            {
                children = layout.Children;
            }
#else
            if (container is Xamarin.Forms.Layout<Xamarin.Forms.View> layout)
            {
                children = layout.Children;
            }
#endif

            if (children != null)
            {
                foreach (var child in children)
                {
                    if (child is Label label)
                    {
                        string text = label.Text?.Trim();
                        if (!string.IsNullOrEmpty(text) && _settingDescriptions.ContainsKey(text))
                        {
                            if (label.FontSize >= SaveStyleLabel.FontSize && label.FontSize <= GPULabel.FontSize)
                            {
                                var (tooltip, description) = _settingDescriptions[text];
                                UIUtils.SetViewCursorOnHandler(label, GameCursorType.Info);
                                UIUtils.SetStyledToolTip(label, tooltip);
                                if (_gamePage != null && _saveFileSettings.Contains(text))
                                    label.TextColor = GHApp.DarkMode ? GHColors.LightBlue : GHColors.DarkBlue;
                                if (!label.GestureRecognizers.Any(g => g is TapGestureRecognizer))
                                {
                                    var tapGesture = new TapGestureRecognizer();
                                    tapGesture.Tapped += (s, e) =>
                                    {
                                        ShowSettingInfoPopup(text, description);
                                    };
                                    label.GestureRecognizers.Add(tapGesture);
                                }
                            }
                        }
                    }
                    else
                    {
                        SetupSettingLabels(child);
                    }
                }
            }
#if GNH_MAUI
            else if (container is Microsoft.Maui.Controls.ScrollView scrollView)
            {
                SetupSettingLabels(scrollView.Content);
            }
            else if (container is Microsoft.Maui.Controls.ContentView contentView)
            {
                SetupSettingLabels(contentView.Content);
            }
#else
            else if (container is Xamarin.Forms.ScrollView scrollView)
            {
                SetupSettingLabels(scrollView.Content);
            }
            else if (container is Xamarin.Forms.ContentView contentView)
            {
                SetupSettingLabels(contentView.Content);
            }
#endif
        }

        private void ShowSettingInfoPopup(string title, string description)
        {
            if (title == "Avoid Rounded Corners")
            {
                /* Read when the popup opens, since the page needs its platform view to read the corners */
                GHDisplayCornerInfo cornerInfo;
                GHScreenCorners.TryGetDisplayCornerInfo(this, out cornerInfo);
                float cornerRadius = cornerInfo.MaxRadius;
                string cornerRadiusText = Math.Round(cornerRadius).ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (cornerRadius <= 0)
                    description += "\n\nThis device reports no rounded corners.";
                else if (cornerInfo.IsEstimated)
                    description += "\n\nThis device reports no rounded corners, so a radius of " + cornerRadiusText + " is assumed.";
                else
                    description += "\n\nThis device reports rounded corners with a radius of " + cornerRadiusText + ".";
            }
            else if (title == "Animation Speed")
            {
                /* Read when the popup opens, since it depends on the selected Map FPS */
                description += GetAnimationSpeedHint();
            }
            PopupTitleLabel.TextColor = GHColors.TitleGoldColor;
            PopupTitleLabel.Text = title;
            UIUtils.SetMarkdownText(PopupLabel, description, true); /* Popups have always a dark background */
            PopupOkButton.IsEnabled = true;
            PopupGrid.IsVisible = true;
        }

        private void SetChildrenDarkModeTextColor(View view, bool darkmode)
        {
            if (view == null) 
                return; 

            if(view is Grid)
            {
                Grid grid = (Grid)view;
                foreach(View child in grid.Children)
                {
                    SetChildrenDarkModeTextColor(child, darkmode);
                }
            }
            else if (view is StackLayout)
            {
                StackLayout layout = (StackLayout)view;
                foreach (View child in layout.Children)
                {
                    SetChildrenDarkModeTextColor(child, darkmode);
                }
            }
            else if (view is Label)
            {
                Label l = (Label)view;
                if(darkmode ? l.TextColor == GHColors.Black : l.TextColor == GHColors.White)
                    l.TextColor = darkmode ? GHColors.White : GHColors.Black;
                else if (darkmode ? l.TextColor == GHColors.Green : l.TextColor == GHColors.LightGreen)
                    l.TextColor = darkmode ? GHColors.LightGreen : GHColors.Green;
                else if (darkmode ? l.TextColor == GHColors.DarkBlue : l.TextColor == GHColors.LightBlue)
                    l.TextColor = darkmode ? GHColors.LightBlue : GHColors.DarkBlue;
            }
#if GNH_MAUI
            else if (view is Microsoft.Maui.Controls.Entry)
            {
                Microsoft.Maui.Controls.Entry l = (Microsoft.Maui.Controls.Entry)view;
                if (darkmode ? l.TextColor == GHColors.Black : l.TextColor == GHColors.White)
                    l.TextColor = darkmode ? GHColors.White : GHColors.Black;
                l.BackgroundColor = darkmode ? GHColors.PickerDarkModeBkgColor : GHColors.PickerLightModeBkgColor;
            }
            else if (view is Microsoft.Maui.Controls.Picker)
            {
                Microsoft.Maui.Controls.Picker l = (Microsoft.Maui.Controls.Picker)view;
                l.TextColor = darkmode ? GHColors.White : GHColors.Black;
                l.TitleColor = darkmode ? GHColors.White : GHColors.Black;
            }
#else
            else if (view is Xamarin.Forms.Entry)
            {
                Xamarin.Forms.Entry l = (Xamarin.Forms.Entry)view;
                if (darkmode ? l.TextColor == GHColors.Black : l.TextColor == GHColors.White)
                    l.TextColor = darkmode ? GHColors.White : GHColors.Black;
            }
            else if (view is Xamarin.Forms.Picker)
            {
                Xamarin.Forms.Picker l = (Xamarin.Forms.Picker)view;
                l.TextColor = darkmode ? GHColors.White : GHColors.Black;
                l.TitleColor = darkmode ? GHColors.White : GHColors.Black;
            }
#endif
        }

        private void SetTournamentModeLabelColors(bool isTournament)
        {
            Color normalColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            Color offColor = GHApp.DarkMode ? GHColors.BrighterRed : GHColors.Red;
            Color defColor = GHApp.DarkMode ? GHColors.LightPink : GHColors.Magenta;
            Color onColor = GHApp.DarkMode ? GHColors.LightGreen : GHColors.Green;
            Color usedOnColor = isTournament ? onColor : normalColor;
            Color usedOffColor = isTournament ? offColor : normalColor;
            Color usedDefColor = isTournament ? defColor : normalColor;

            TournamentLabel.TextColor = TournamentSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            RecordLabel.TextColor = RecordSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            AutoUploadReplaysLabel.TextColor = AutoUploadReplaysSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            SaveStyleLabel.TextColor = SaveStylePicker.IsEnabled ? usedDefColor : GHColors.Gray;
            PostGameStatusLabel.TextColor = PostGameStatusSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            PostXlogLabel.TextColor = PostXlogSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            PostReplaysLabel.TextColor = PostReplaysSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            PostBonesLabel.TextColor = PostBonesSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            AllowBonesLabel.TextColor = AllowBonesSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            GZipLabel.TextColor = GZipSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            SaveFileTrackingLabel.TextColor = SaveFileTrackingSwitch.IsEnabled ? usedOnColor : GHColors.Gray;
            DebugPostChannelLabel.TextColor = DebugPostChannelSwitch.IsEnabled ? usedOffColor : GHColors.Gray;

            CustomWebHookLinkTitleLabel.TextColor = usedDefColor;
            AccountTitleLabel.TextColor = usedDefColor;
            PostingTitleLabel.TextColor = usedDefColor;
            PostXlogUserNameLabel.TextColor = usedOnColor;
            PostXlogPasswordLabel.TextColor = usedOnColor;
            CloudStorageTitleLabel.TextColor = usedDefColor;
        }

        /* The Default item (value -1), then the Map FPS values the refresh rate offers, ascending; an unknown rate counts as 60 Hz */
        private static List<MapRefreshRateItem> BuildMapRefreshRateItems(int roundedRefreshRate, bool platformLoop)
        {
            int rate = roundedRefreshRate > 0 ? roundedRefreshRate : 60;
            List<MapRefreshRateItem> list = new List<MapRefreshRateItem>();
            int defaultFps = UIUtils.GetDefaultMapFPS(rate, platformLoop);
            string defaultText = UIUtils.GetMapFPSText(defaultFps, rate);
            list.Add(new MapRefreshRateItem("Default (" + defaultText + " FPS)", true, -1, defaultFps, defaultText));
            foreach (int fps in UIUtils.GetOfferedMapFPS(rate))
            {
                string text = UIUtils.GetMapFPSText(fps, rate);
                list.Add(new MapRefreshRateItem(text + " FPS", false, fps, fps, text));
            }
            return list;
        }

        /* Selects the Menu and Text Size item matching the current setting, else 100% */
        private void SelectMenuTextSizeItem()
        {
            float current = GHApp.MenuTextSizeScale;
            int index = 0;
            int i;
            for (i = 0; i < GHApp.MenuTextSizeScaleItems.Count; i++)
            {
                if (Math.Abs(GHApp.MenuTextSizeScaleItems[i].Value - current) < 0.001f)
                {
                    index = i;
                    break;
                }
            }
            MenuTextSizePicker.SelectedIndex = index;
        }

        /* Selects the item with this Map FPS value; the Default item for -1 or a value that is not offered */
        private void SelectMapRefreshRateItem(int mapRefreshSetting)
        {
            var source = RefreshRatePicker.ItemsSource;
            if (source == null)
                return;

            int defaultIdx = -1;
            int i;
            for (i = 0; i < source.Count; i++)
            {
                MapRefreshRateItem item = source[i] as MapRefreshRateItem;
                if (item == null)
                    continue;
                if (item.IsDefault)
                {
                    if (defaultIdx < 0)
                        defaultIdx = i;
                }
                else if (mapRefreshSetting > 0 && item.Value == mapRefreshSetting)
                {
                    RefreshRatePicker.SelectedIndex = i;
                    return;
                }
            }
            if (defaultIdx >= 0)
                RefreshRatePicker.SelectedIndex = defaultIdx;
        }

        /* Rebuilds the Map FPS list for the current refresh rate and render loop, keeping the selection where it is still offered */
        private void UpdateDefaultMapRefreshRate()
        {
            int selectedSetting = -1;
            MapRefreshRateItem selected = RefreshRatePicker.SelectedItem as MapRefreshRateItem;
            if (selected != null && !selected.IsDefault)
                selectedSetting = selected.Value;
#if WINDOWS
            int roundedRefreshRate = (int)DisplaySettingsHelper.GetCurrentResolution()?.RefreshRate;
#else
            int roundedRefreshRate = GetMapFpsListRefreshRate();
#endif
            RefreshRatePicker.ItemsSource = BuildMapRefreshRateItems(roundedRefreshRate, PlatformRenderLoopGrid.IsVisible && PlatformRenderLoopSwitch.IsToggled);
            SelectMapRefreshRateItem(selectedSetting);
            /* The picker raises no event when the index stays the same */
            UpdateAnimationSpeedItems();
        }

        private void RefreshRatePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateAnimationSpeedItems();
        }

        private static readonly GHAnimationSpeed[] _animationSpeedsFastestFirst =
        {
            GHAnimationSpeed.Quadruple, GHAnimationSpeed.Triple, GHAnimationSpeed.Double, GHAnimationSpeed.Faster,
            GHAnimationSpeed.Normal, GHAnimationSpeed.Slower, GHAnimationSpeed.Half
        };

        /* The speed picked last, kept while the page is open even when the selected Map FPS does not offer it */
        private GHAnimationSpeed _pickedAnimationSpeed = GHMapFps.DefaultAnimationSpeed;
        private bool _updatingAnimationSpeedItems = false;

        private void AnimationSpeedPicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            AnimationSpeedItem item = AnimationSpeedPicker.SelectedItem as AnimationSpeedItem;
            if (!_updatingAnimationSpeedItems && item != null)
                _pickedAnimationSpeed = item.Value;
        }

        /* Lists the speeds the selected Map FPS offers, and selects the one picked last, or Normal when it is not offered */
        private void UpdateAnimationSpeedItems()
        {
            MapRefreshRateItem mapFpsItem = RefreshRatePicker.SelectedItem as MapRefreshRateItem;
            if (mapFpsItem == null)
                return;

            List<AnimationSpeedItem> items = new List<AnimationSpeedItem>();
            int normalIndex = 0;
            int pickedIndex = -1;
            foreach (GHAnimationSpeed speed in _animationSpeedsFastestFirst)
            {
                double factor = GHMapFps.GetAnimationSpeedFactor(speed, mapFpsItem.EffectiveFps);
                if (factor <= 0.0)
                    continue;
                if (speed == GHAnimationSpeed.Normal)
                    normalIndex = items.Count;
                if (speed == _pickedAnimationSpeed)
                    pickedIndex = items.Count;
                items.Add(new AnimationSpeedItem(speed == GHAnimationSpeed.Normal ? "Normal"
                    : speed + " (" + (int)Math.Round(100.0 * factor) + "%)", speed));
            }

            _updatingAnimationSpeedItems = true;
            try
            {
                AnimationSpeedPicker.ItemsSource = items;
                AnimationSpeedPicker.SelectedIndex = -1; /* The picker keeps its index, but not its text, when its items change */
                AnimationSpeedPicker.SelectedIndex = pickedIndex >= 0 ? pickedIndex : normalIndex;
            }
            finally
            {
                _updatingAnimationSpeedItems = false;
            }
        }

        /* The speeds the selected Map FPS does not offer, with the Map FPS values of this screen that do; empty when there
           are none */
        private string GetAnimationSpeedHint()
        {
            MapRefreshRateItem mapFpsItem = RefreshRatePicker.SelectedItem as MapRefreshRateItem;
            if (mapFpsItem == null)
                return "";

            List<string> speeds = new List<string>();
            foreach (GHAnimationSpeed speed in _animationSpeedsFastestFirst)
            {
                if (GHMapFps.GetAnimationSpeedFactor(speed, mapFpsItem.EffectiveFps) > 0.0)
                    continue;

                string choices = "";
                foreach (object obj in RefreshRatePicker.ItemsSource)
                {
                    MapRefreshRateItem item = obj as MapRefreshRateItem;
                    if (item != null && !item.IsDefault && GHMapFps.GetAnimationSpeedFactor(speed, item.EffectiveFps) > 0.0)
                        choices += (choices == "" ? "" : "/") + item.FpsText;
                }
                if (choices != "")
                    speeds.Add(speed + " (needs " + choices + " FPS)");
            }
            return speeds.Count > 0 ? "\n\nNot offered at " + mapFpsItem.FpsText + " FPS: " + string.Join(", ", speeds) + "." : "";
        }

        /* The refresh rate the Map FPS list is built for. The Windows Avalonia flavor reads the display mode's rate,
           which a Screen Resolution change sets at once, while GHApp's measured rate takes a moment to follow it */
        private static int GetMapFpsListRefreshRate()
        {
#if WINDOWS_AVALONIA
            ScreenResolutionItem current = DisplaySettingsHelper.GetCurrentResolution();
            if (current != null && current.RefreshRate > 1)
                return (int)current.RefreshRate;
#endif
            return GHApp.RoundedReconciledRefreshRate;
        }

        private async Task SetSettingValues()
        {
            _doChangeVolume = false;

            if (CursorPicker.SelectedIndex > -1)
            {
                if (_gamePage != null)
                    _gamePage.CursorStyle = (TTYCursorStyle)CursorPicker.SelectedIndex;
                Preferences.Set("CursorStyle", CursorPicker.SelectedIndex);
            }

            if (GraphicsPicker.SelectedIndex > -1)
            {
                if (_gamePage != null)
                    _gamePage.GraphicsStyle = (GHGraphicsStyle)GraphicsPicker.SelectedIndex;
                Preferences.Set("GraphicsStyle", GraphicsPicker.SelectedIndex);
            }

            if (GridOpacityPicker.SelectedIndex > -1 && GridOpacityPicker.SelectedItem != null)
            {
                if (_gamePage != null)
                    _gamePage.GridOpacity = GridOpacityPicker.SelectedIndex;
                Preferences.Set("GridOpacity", GridOpacityPicker.SelectedIndex);
            }

            if (RefreshRatePicker.SelectedIndex > -1 && RefreshRatePicker.SelectedItem != null && RefreshRatePicker.SelectedItem is MapRefreshRateItem)
            {
                MapRefreshRateItem refreshRateItem = (MapRefreshRateItem)RefreshRatePicker.SelectedItem;
                int mapRefreshSetting = refreshRateItem.IsDefault ? -1 : refreshRateItem.Value;
                if (_gamePage != null)
                    _gamePage.MapRefreshRate = mapRefreshSetting;
                Preferences.Set("MapRefreshFPS", mapRefreshSetting);
            }

            if (ScreenScalePicker.SelectedIndex > -1 && ScreenScalePicker.SelectedItem != null && ScreenScalePicker.SelectedItem is ScreenScaleItem)
            {
                float val = ((ScreenScaleItem)ScreenScalePicker.SelectedItem).Value;
                GHApp.CustomScreenScale = val;
                Preferences.Set("CustomScreenScale", val);
            }

            ScreenScaleItem menuTextSizeItem = MenuTextSizePicker.SelectedItem as ScreenScaleItem;
            if (menuTextSizeItem != null)
            {
                GHApp.MenuTextSizeScale = menuTextSizeItem.Value;
                Preferences.Set("MenuTextSizeScale", menuTextSizeItem.Value);
            }

            if (ScreenResolutionGrid.IsVisible && ScreenResolutionPicker.SelectedIndex >= 0 && ScreenResolutionPicker.SelectedItem != null)
            {
                ScreenResolutionItem item = ScreenResolutionPicker.SelectedItem as ScreenResolutionItem;
                if (item != null)
                {
                    GHApp.CustomScreenResolutionWidth = item.Width;
                    GHApp.CustomScreenResolutionHeight = item.Height;
                    GHApp.CustomScreenResolutionRefreshRate = item.RefreshRate;
                    GHApp.CustomScreenResolutionPriority = item.ListPriority;
                    Preferences.Set("CustomScreenResolutionWidth", (int)item.Width);
                    Preferences.Set("CustomScreenResolutionHeight", (int)item.Height);
                    Preferences.Set("CustomScreenResolutionRefreshRate", (int)item.RefreshRate);
                    Preferences.Set("CustomScreenResolutionPriority", (int)item.ListPriority);
                }
            }

            /* macOS: only stored; read when the game starts. Stored only when it differs from the default. */
            if (GHApp.IsMetalRenderingStartupSetting && MetalGrid.IsVisible && MetalSwitch.IsEnabled)
            {
                if (MetalSwitch.IsToggled == GHConstants.DefaultUseMetalRenderingMac)
                {
                    if (Preferences.ContainsKey("UseMetal"))
                        Preferences.Remove("UseMetal");
                }
                else
                    Preferences.Set("UseMetal", MetalSwitch.IsToggled);
            }
            /* Before the GPU cache levels, which the backend clamps */
            else if (MetalGrid.IsVisible && MetalSwitch.IsEnabled)
            {
                bool metal = MetalSwitch.IsToggled;
                bool backendChanged = metal != GHApp.UseMetal;
                GHApp.UseMetal = metal;
                /* Stored only when it differs from the default, so a revised default reaches users who never changed it */
                if (metal == GHApp.IsUseMetalDefault)
                {
                    if (Preferences.ContainsKey("UseMetal"))
                        Preferences.Remove("UseMetal");
                }
                else
                    Preferences.Set("UseMetal", metal);
                if (backendChanged)
                    GHApp.ApplyGPUCacheLimits(metal);
            }

            /* A level is stored only when picked, so a clamped one does not replace a larger level that the other backend allows */
            if (PrimaryGPUCachePicker.SelectedIndex > -1 && PrimaryGPUCachePicker.SelectedItem != null && PrimaryGPUCachePicker.SelectedItem is CacheSizeItem)
            {
                long size = ((CacheSizeItem)PrimaryGPUCachePicker.SelectedItem).Size;
                /* Set first: a canvas that gets a new GRContext applies this value to it */
                GHApp.PrimaryGPUCacheLimit = size;
                if (_gamePage != null)
                    _gamePage.SetPrimaryCanvasResourceCacheLimit(size);
                if (size != _primaryGPUCacheShownSize)
                    Preferences.Set("PrimaryGPUCacheLimit", size);
            }

            if (SecondaryGPUCachePicker.SelectedIndex > -1 && SecondaryGPUCachePicker.SelectedItem != null && SecondaryGPUCachePicker.SelectedItem is CacheSizeItem)
            {
                long size = ((CacheSizeItem)SecondaryGPUCachePicker.SelectedItem).Size;
                GHApp.SecondaryGPUCacheLimit = size;
                if (_gamePage != null)
                    _gamePage.SetSecondaryCanvasResourceCacheLimit(size);
                if (size != _secondaryGPUCacheShownSize)
                    Preferences.Set("SecondaryGPUCacheLimit", size);
            }

            if (_gamePage != null)
                _gamePage.ShowMemory = MemorySwitch.IsToggled;
            Preferences.Set("ShowMemory", MemorySwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowFPS = FPSSwitch.IsToggled;
            Preferences.Set("ShowFPS", FPSSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowBattery = BatterySwitch.IsToggled;
            Preferences.Set("ShowBattery", BatterySwitch.IsToggled);

            if (_gamePage != null)
            {
                _gamePage.WarnLowDiskSpace = WarnLowDiskSpaceSwitch.IsToggled;
                if (WarnLowDiskSpaceSwitch.IsToggled)
                    GHApp.UpdateFreeDiskSpace();
            }
            Preferences.Set("WarnLowDiskSpace", WarnLowDiskSpaceSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowZoom = ZoomSwitch.IsToggled;
            Preferences.Set("ShowZoom", ZoomSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowRecording = ShowRecordingSwitch.IsToggled;
            Preferences.Set("ShowRecording", ShowRecordingSwitch.IsToggled);

            if(MipMapGrid.IsVisible && MipMapSwitch.IsEnabled)
            {
                GHApp.UseMipMap = MipMapSwitch.IsToggled;
                if (_gamePage != null)
                    _gamePage.UseMainMipMap = MipMapSwitch.IsToggled;
                Preferences.Set("UseMainMipMap", MipMapSwitch.IsToggled);
            }

            GHApp.UseGPU = GPUSwitch.IsToggled;
            if (_gamePage != null)
                _gamePage.UseMainGLCanvas = GPUSwitch.IsToggled;
            Preferences.Set("UseMainGLCanvas", GPUSwitch.IsToggled);

            if (PlatformRenderLoopGrid.IsVisible && PlatformRenderLoopSwitch.IsEnabled)
            {
                bool usingBefore = GHApp.UsePlatformRenderLoop;
                GHApp.UsePlatformRenderLoop = PlatformRenderLoopSwitch.IsToggled;
                Preferences.Set("UsePlatformRenderLoop", PlatformRenderLoopSwitch.IsToggled);
                if (_gamePage != null)
                    _gamePage.PlatformRenderLoopToggled = true;
                if (PlatformRenderLoopSwitch.IsToggled != usingBefore)
                {
                    if (GHApp.IsAndroid)
                    {
                        if (PlatformRenderLoopSwitch.IsToggled)
                            GHApp.PlatformService.RevertAnimatorDuration(false);
                        else
                            GHApp.PlatformService.OverrideAnimatorDuration();
                    }
                    if (!PlatformRenderLoopSwitch.IsToggled)
                        GHApp.StopRenderingStopwatch();
                }
            }

            GHApp.DisableAuxGPU = DisableAuxGPUSwitch.IsToggled;
            Preferences.Set("DisableAuxiliaryGLCanvas", DisableAuxGPUSwitch.IsToggled);
            bool useAuxGPU = GPUSwitch.IsToggled && !DisableAuxGPUSwitch.IsToggled;
            GHApp.UseAuxGPU = useAuxGPU;
            if (_gamePage != null)
                _gamePage.UseAuxiliaryGLCanvas = useAuxGPU;
            Preferences.Set("UseAuxiliaryGLCanvas", useAuxGPU);

            GHApp.AllowBones = AllowBonesSwitch.IsToggled;
            Preferences.Set("AllowBones", AllowBonesSwitch.IsToggled);
            //GHApp.AllowPet = AllowPetSwitch.IsToggled; //Use MirroredPetsNotGifted below instead
            //Preferences.Set("AllowPet", AllowPetSwitch.IsToggled);

            if (RecordSwitch.IsEnabled)
            {
                GHApp.RecordGame = RecordSwitch.IsToggled;
                Preferences.Set("RecordGame", RecordSwitch.IsToggled);
            }

            GHApp.AutoUploadReplays = AutoUploadReplaysSwitch.IsToggled;
            Preferences.Set("AutoUploadReplays", AutoUploadReplaysSwitch.IsToggled);

            if (GZipSwitch.IsEnabled)
            {
                GHApp.UseGZipForReplays = GZipSwitch.IsToggled;
                Preferences.Set("UseGZipForReplays", GZipSwitch.IsToggled);
            }
            if (FixRectsSwitch.IsEnabled)
            {
                GHApp.FixRects = FixRectsSwitch.IsToggled;
                Preferences.Set("FixRects", FixRectsSwitch.IsToggled);
            }
            if (FixVerticalSwitch.IsEnabled)
            {
                GHApp.FixFiltering = FixVerticalSwitch.IsToggled;
                Preferences.Set("FixFiltering", FixVerticalSwitch.IsToggled);
            }
            if (RuntimeEffectsSwitch.IsEnabled)
            {
                GHApp.RuntimeEffects = RuntimeEffectsSwitch.IsToggled;
                Preferences.Set("RuntimeEffects", RuntimeEffectsSwitch.IsToggled);
            }
            if (TileBatchingGrid.IsVisible && TileBatchingSwitch.IsEnabled)
            {
                GHApp.UseTileBatching = TileBatchingSwitch.IsToggled;
                Preferences.Set("UseTileBatching", TileBatchingSwitch.IsToggled);
            }
            if (TextBlobCachingGrid.IsVisible && TextBlobCachingSwitch.IsEnabled)
            {
                GHApp.UseTextBlobCaching = TextBlobCachingSwitch.IsToggled;
                Preferences.Set("UseTextBlobCaching", TextBlobCachingSwitch.IsToggled);
            }
            if (SurfaceViewGrid.IsVisible && SurfaceViewSwitch.IsEnabled)
            {
                GHApp.UseSurfaceView = SurfaceViewSwitch.IsToggled;
                /* Stored only when it differs from the default, so a revised default reaches users who never changed it */
                if (SurfaceViewSwitch.IsToggled == GHApp.IsUseSurfaceViewDefault)
                {
                    if (Preferences.ContainsKey("UseSurfaceView"))
                        Preferences.Remove("UseSurfaceView");
                }
                else
                    Preferences.Set("UseSurfaceView", SurfaceViewSwitch.IsToggled);
            }

            GHApp.EmptyWishIsNothing = EmptyWishIsNothingSwitch.IsToggled;
            Preferences.Set("EmptyWishIsNothing", EmptyWishIsNothingSwitch.IsToggled);

            /* There's an iflag but not a corresponding option; iflag just need to be set always to the same value as here */
            GHApp.GetPositionArrows = GetPositionArrowsSwitch.IsToggled;
            Preferences.Set("GetPositionArrows", GetPositionArrowsSwitch.IsToggled);
            if (_gamePage != null)
                _gamePage.SetGetPositionArrows(GetPositionArrowsSwitch.IsToggled);
            GHApp.GetPositionLookArrows = GetPositionLookArrowsSwitch.IsToggled;
            Preferences.Set("GetPositionLookArrows", GetPositionLookArrowsSwitch.IsToggled);
            if (_gamePage != null)
                _gamePage.SetGetPositionLookArrows(GetPositionLookArrowsSwitch.IsToggled);

            /* This is flags, saved in save file */
            GHApp.MirroredCharacterClickAction = CharacterClickActionSwitch.IsToggled;
            if (_gamePage != null) /* During game only doubles as the option; outside of game sets the default */
                _gamePage.SetCharacterClickAction(CharacterClickActionSwitch.IsToggled);
            else
                Preferences.Set("CharacterClickAction", CharacterClickActionSwitch.IsToggled);

            /* This is an iflag, not saved in the save file */
            GHApp.MirroredMetricSystem = MetricSystemSwitch.IsToggled;
            Preferences.Set("MetricSystem", MetricSystemSwitch.IsToggled);
            if (_gamePage != null)
                _gamePage.SetMetricSystem(MetricSystemSwitch.IsToggled);

            /* There's an iflag but not a corresponding option; iflag just need to be set always to the same value as here */
            GHApp.MirroredDiceAsRanges = DiceAsRangesSwitch.IsToggled;
            Preferences.Set("DiceAsRanges", DiceAsRangesSwitch.IsToggled);
            if (_gamePage != null)
                _gamePage.SetDiceAsRanges(DiceAsRangesSwitch.IsToggled);

            GHApp.MirroredDamageFormula = DamageFormulaSwitch.IsToggled;
            Preferences.Set("DamageFormula", DamageFormulaSwitch.IsToggled);
            if (_gamePage != null)
                _gamePage.SetDamageFormula(DamageFormulaSwitch.IsToggled);

            /* There's an iflag but not a corresponding option; iflag just need to be set always to the same value as here */
            GHApp.MirroredWornShowsEquipment = WornShowsEquipmentSwitch.IsToggled;
            Preferences.Set("WornShowsEquipment", WornShowsEquipmentSwitch.IsToggled);
            if (_gamePage != null)
                _gamePage.SetWornShowsEquipment(WornShowsEquipmentSwitch.IsToggled);

            /* This is flags, saved in save file */
            GHApp.MirroredPetsNotGifted = !AllowPetSwitch.IsToggled;
            if (_gamePage != null) /* During game only doubles as the option; outside of game sets the default */
                _gamePage.SetNoPetsPreference(!AllowPetSwitch.IsToggled);
            else
                Preferences.Set("AllowPet", AllowPetSwitch.IsToggled);

            /* This is flags, saved in save file */
            GHApp.MirroredAutoDig = AutoDigSwitch.IsToggled;
            if (_gamePage != null) /* During game only doubles as the option; outside of game sets the default */
                _gamePage.SetAutoDig(AutoDigSwitch.IsToggled);
            else
                Preferences.Set("AutoDig", AutoDigSwitch.IsToggled);

            /* This is flags, saved in save file */
            GHApp.MirroredIgnoreStopping = IgnoreStoppingSwitch.IsToggled;
            if (_gamePage != null) /* During game only doubles as the option; outside of game sets the default */
                _gamePage.SetIgnoreStopping(IgnoreStoppingSwitch.IsToggled);
            else
                Preferences.Set("IgnoreStopping", IgnoreStoppingSwitch.IsToggled);

            bool spellFavoritesInitialAddWasOn = GHApp.SpellFavoritesInitialAdd;
            GHApp.SpellFavoritesInitialAdd = SpellFavoritesInitialAddSwitch.IsToggled;
            Preferences.Set("SpellFavoritesInitialAdd", SpellFavoritesInitialAddSwitch.IsToggled);
            /* A running game gets the change at once */
            if (_gamePage != null && spellFavoritesInitialAddWasOn != GHApp.SpellFavoritesInitialAdd)
                _gamePage.SetSpellHotbarAutoAddInitial();

            bool spellFavoritesAutoAddWasOn = GHApp.SpellFavoritesAutoAdd;
            GHApp.SpellFavoritesAutoAdd = SpellFavoritesAutoAddSwitch.IsToggled;
            Preferences.Set("GamepadSpellHotbarAutoAdd", SpellFavoritesAutoAddSwitch.IsToggled);
            /* A running game gets the change at once */
            if (_gamePage != null && spellFavoritesAutoAddWasOn != GHApp.SpellFavoritesAutoAdd)
                _gamePage.SetSpellHotbarAutoAdd();

            if (MouseSettingsLayout.IsVisible)
            {
                if (RightMousePicker.SelectedIndex > -1 && RightMousePicker.SelectedItem != null && RightMousePicker.SelectedItem is MouseCommandItem)
                {
                    GHApp.MirroredRightMouseCommand = ((MouseCommandItem)RightMousePicker.SelectedItem).Value;
                    if (_gamePage != null)  /* During game only doubles as the option; outside of game sets the default */
                        _gamePage.SetRightMouseCommand(((MouseCommandItem)RightMousePicker.SelectedItem).Value);
                    else
                        Preferences.Set("RightMouseCommand", ((MouseCommandItem)RightMousePicker.SelectedItem).Value);
                }
            }

            if (MouseSettingsLayout.IsVisible)
            {
                if (MiddleMousePicker.SelectedIndex > -1 && MiddleMousePicker.SelectedItem != null && MiddleMousePicker.SelectedItem is MouseCommandItem)
                {
                    GHApp.MirroredMiddleMouseCommand = ((MouseCommandItem)MiddleMousePicker.SelectedItem).Value;
                    if (_gamePage != null)  /* During game only doubles as the option; outside of game sets the default */
                        _gamePage.SetMiddleMouseCommand(((MouseCommandItem)MiddleMousePicker.SelectedItem).Value);
                    else
                        Preferences.Set("MiddleMouseCommand", ((MouseCommandItem)MiddleMousePicker.SelectedItem).Value);
                }
            }

            GHApp.MirroredEngraveQuickText = EngraveQuickEntry.Text;
            Preferences.Set("EngraveQuickText", EngraveQuickEntry.Text);
            GHApp.RecordEngraveQuickText(EngraveQuickEntry.Text);
            if (_gameMenuPage != null)
                _gamePage.SetEngraveQuickText(EngraveQuickEntry.Text);

            if (EngraveQuickPicker.SelectedIndex >= 0)
            {
                GHApp.MirroredEngraveQuickStyle = EngraveQuickPicker.SelectedIndex;
                Preferences.Set("EngraveQuickStyle", EngraveQuickPicker.SelectedIndex);
                if (_gameMenuPage != null)
                    _gamePage.SetEngraveQuickStyle(EngraveQuickPicker.SelectedIndex);
            }

            GHApp.OkOnDoubleClick = DoubleClickSwitch.IsToggled;
            Preferences.Set("OkOnDoubleClick", DoubleClickSwitch.IsToggled);
            GHApp.HoverInGetPosition = HoverInGetPositionSwitch.IsToggled;
            Preferences.Set("HoverInGetPosition", HoverInGetPositionSwitch.IsToggled);

            GHApp.PostingGameStatus = PostGameStatusSwitch.IsToggled;
            Preferences.Set("PostingGameStatus", PostGameStatusSwitch.IsToggled);
#if !SENTRY
            GHApp.PostingDiagnosticData = PostDiagnosticDataSwitch.IsToggled;
            Preferences.Set("PostingDiagnosticData", PostDiagnosticDataSwitch.IsToggled);
#endif
            GHApp.PostingXlogEntries = PostXlogSwitch.IsToggled;
            Preferences.Set("PostingXlogEntries", PostXlogSwitch.IsToggled);
            GHApp.PostingReplays = PostReplaysSwitch.IsToggled;
            Preferences.Set("PostingReplays", PostReplaysSwitch.IsToggled);
            GHApp.PostingBonesFiles = PostBonesSwitch.IsToggled;
            Preferences.Set("PostingBonesFiles", PostBonesSwitch.IsToggled);
            GHApp.BonesUserListIsBlack = BonesListSwitch.IsToggled;
            Preferences.Set("BonesUserListIsBlack", BonesListSwitch.IsToggled);
            
            GHApp.CustomGameStatusLink = _customGameStatusLink;
            Preferences.Set("CustomGameStatusLink", _customGameStatusLink);

            GHApp.CustomXlogAccountLink = _customXlogAccountLink;
            Preferences.Set("CustomXlogAccountLink", _customXlogAccountLink);
            GHApp.CustomXlogPostLink = _customXlogPostLink;
            Preferences.Set("CustomXlogPostLink", _customXlogPostLink);
            /* Credentials go to the platform secure store, never to Preferences. If the
               store is unavailable they stay in memory for this session only, and the
               player is told below. */
            bool securestoreok = true;
            bool cloudAccessChanged = GHApp.XlogUserName != PostXlogUserNameEntry.Text
                || GHApp.XlogPassword != PostXlogPasswordEntry.Text
                || GHApp.CustomCloudStorageConnectionString != _customCloudStorageConnectionString;
            GHApp.XlogUserName = PostXlogUserNameEntry.Text;
            securestoreok &= SetSecureCredential(GHConstants.SecureXlogUserNameKey, PostXlogUserNameEntry.Text);
            GHApp.XlogPassword = PostXlogPasswordEntry.Text;
            securestoreok &= SetSecureCredential(GHConstants.SecureXlogPasswordKey, PostXlogPasswordEntry.Text);
            GHApp.BonesAllowedUsers = BonesAllowedUsersEntry.Text;
            Preferences.Set("BonesAllowedUsers", BonesAllowedUsersEntry.Text);
            GHApp.XlogReleaseAccount = XlogReleaseAccountSwitch.IsToggled;
            Preferences.Set("XlogReleaseAccount", XlogReleaseAccountSwitch.IsToggled);
            if (GHApp.IsDebug)
            {
                GHApp.ForcePostBones = ForcePostBonesSwitch.IsToggled;
                Preferences.Set("ForcePostBones", ForcePostBonesSwitch.IsToggled);
            }
            if (SaveFileTrackingGrid.IsVisible)
            {
                GHApp.SaveFileTracking = SaveFileTrackingSwitch.IsToggled;
                Preferences.Set("SaveFileTracking", SaveFileTrackingSwitch.IsToggled);
            }

            GHApp.CustomCloudStorageConnectionString = _customCloudStorageConnectionString;
            securestoreok &= SetSecureCredential(GHConstants.SecureCloudStorageConnectionStringKey, _customCloudStorageConnectionString);
            if (cloudAccessChanged)
                GHApp.ClearCloudGrantCache();

            GHApp.XlogCredentialsIncorrect = false;
            if (!GHApp.AreCredentialsVerified(PostXlogUserNameEntry.Text, PostXlogPasswordEntry.Text))
                GHApp.SetXlogUserNameVerified(false, null, null);

            if (GHApp.HasInternetAccess && !GHApp.XlogUserNameVerified && !string.IsNullOrEmpty(GHApp.XlogUserName))
            {
                PopupTitleLabel.TextColor = GHColors.TitleGoldColor;
                PopupTitleLabel.Text = "Credentials Verification";
                PopupLabel.Text = "Verifying credentials... Please wait.";
                PopupOkButton.IsVisible = false;
                Thickness oldThickness = PopupFrame.Padding;
                PopupFrame.Padding = new Thickness(12, 18, 12, 30);
                PopupGrid.IsVisible = true;
                await GHApp.TryVerifyXlogUserNameAsync(true);
                if (!GHApp.XlogUserNameVerified)
                {
                    PopupTitleLabel.TextColor = GHColors.BrighterRed;
                    PopupTitleLabel.Text = "Login Failed";
                    PopupLabel.Text = "Logging in to " + (GHApp.IsDebug && !GHApp.XlogReleaseAccount ? "Test " : "") + "GnollHack Server failed.";
                    await Task.Delay(500);
                }
                else
                {
                    PopupTitleLabel.TextColor = GHColors.BrighterGreen;
                    PopupTitleLabel.Text = "Login Success";
                    PopupLabel.Text = "Logging in to " + (GHApp.IsDebug && !GHApp.XlogReleaseAccount ? "Test " : "") + "GnollHack Server was successful.";
                    await Task.Delay(350);
                }
                PopupTitleLabel.TextColor = GHColors.TitleGoldColor;
                PopupOkButton.IsVisible = true;
                PopupFrame.Padding = oldThickness;
                PopupGrid.IsVisible = false;
            }

            if (_gamePage != null)
                _gamePage.MapGrid = GridSwitch.IsToggled;
            Preferences.Set("MapGrid", GridSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.HitPointBars = HitPointBarSwitch.IsToggled;
            Preferences.Set("HitPointBars", HitPointBarSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.DamageFlash = DamageFlashSwitch.IsToggled;
            Preferences.Set("ShowDamageFlash", DamageFlashSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.CriticalHealthGlow = CriticalHealthGlowSwitch.IsToggled;
            Preferences.Set("CriticalHealthGlow", CriticalHealthGlowSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.CriticalStatusGlow = CriticalStatusGlowSwitch.IsToggled;
            Preferences.Set("CriticalStatusGlow", CriticalStatusGlowSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowOrbEffects = OrbEffectsSwitch.IsToggled;
            Preferences.Set("ShowOrbEffects", OrbEffectsSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ClassicStatusBar = ClassicStatusBarSwitch.IsToggled;
            Preferences.Set("ClassicStatusBar", ClassicStatusBarSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.DesktopStatusBar = DesktopStatusBarSwitch.IsToggled;
            Preferences.Set("DesktopStatusBar", DesktopStatusBarSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.DesktopButtons = DesktopButtonsSwitch.IsToggled;
            Preferences.Set("DesktopButtons", DesktopButtonsSwitch.IsToggled);

            if(MenuFadeEffectsGrid.IsVisible)
            {
                if (_gamePage != null)
                    _gamePage.MenuFadeEffects = MenuFadeEffectsSwitch.IsToggled;
                Preferences.Set("MenuFadeEffects", MenuFadeEffectsSwitch.IsToggled);
            }

            if (_gamePage != null)
                _gamePage.MenuHighFilterQuality = MenuHighFilterQualitySwitch.IsToggled;
            Preferences.Set("MenuHighFilterQuality", MenuHighFilterQualitySwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.MenuHighlightedKeys = MenuHighlightedKeysSwitch.IsToggled;
            Preferences.Set("MenuHighlightedKeys", MenuHighlightedKeysSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowScore = ShowScoreSwitch.IsToggled;
            Preferences.Set("ShowScore", ShowScoreSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowXP = ShowXPSwitch.IsToggled;
            Preferences.Set("ShowXP", ShowXPSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.RightAligned2ndRow = RightAligned2ndRowSwitch.IsToggled;
            Preferences.Set("RightAligned2ndRow", RightAligned2ndRowSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowPets = PetSwitch.IsToggled;
            Preferences.Set("ShowPets", PetSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowOrbs = OrbSwitch.IsToggled;
            Preferences.Set("ShowOrbs", OrbSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowMaxHealthInOrb = MaxHealthInOrbSwitch.IsToggled;
            Preferences.Set("ShowMaxHealthInOrb", MaxHealthInOrbSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowMaxManaInOrb = MaxManaInOrbSwitch.IsToggled;
            Preferences.Set("ShowMaxManaInOrb", MaxManaInOrbSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.PlayerMark = PlayerMarkSwitch.IsToggled;
            Preferences.Set("PlayerMark", PlayerMarkSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.MonsterTargeting = MonsterTargetingSwitch.IsToggled;
            Preferences.Set("MonsterTargeting", MonsterTargetingSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.WalkArrows = WalkArrowSwitch.IsToggled;
            Preferences.Set("WalkArrows", WalkArrowSwitch.IsToggled);

            GHApp.DrawWallEnds = WallEndSwitch.IsToggled;
            if (_gamePage != null)
                _gamePage.DrawWallEnds = WallEndSwitch.IsToggled;
            Preferences.Set("DrawWallEnds", WallEndSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.BreatheAnimations = BreatheAnimationSwitch.IsToggled;
            Preferences.Set("BreatheAnimations", BreatheAnimationSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ItemTwinkles = ItemTwinklesSwitch.IsToggled;
            Preferences.Set("ShowItemTwinkles", ItemTwinklesSwitch.IsToggled);

            AnimationSpeedItem animationSpeedItem = AnimationSpeedPicker.SelectedItem as AnimationSpeedItem;
            if (animationSpeedItem != null)
            {
                if (_gamePage != null)
                    _gamePage.AnimationSpeed = animationSpeedItem.Value;
                Preferences.Set("AnimationSpeed", (int)animationSpeedItem.Value);
            }

            if (_gamePage != null)
                _gamePage.LongerMessageHistory = LongerMessageHistorySwitch.IsToggled;
            GHApp.SavedLongerMessageHistory = LongerMessageHistorySwitch.IsToggled;

            if (_gamePage != null)
                _gamePage.HideMessageHistory = HideMessageHistorySwitch.IsToggled;
            GHApp.SavedHideMessageHistory = HideMessageHistorySwitch.IsToggled;

            //if (_gamePage != null)
            //    _gamePage.ShowPut2BagContextCommand = Put2BagSwitch.IsToggled;
            //Preferences.Set("ShowPut2BagContextCommand", Put2BagSwitch.IsToggled);

            //if (_gamePage != null)
            //    _gamePage.ShowPrevWepContextCommand = PrevWepSwitch.IsToggled;
            //Preferences.Set("ShowPrevWepContextCommand", PrevWepSwitch.IsToggled);

            GHApp.HideAndroidNavigationBar = NavBarSwitch.IsToggled;
            Preferences.Set("HideAndroidNavigationBar", GHApp.HideAndroidNavigationBar);

            GHApp.HideiOSStatusBar = StatusBarSwitch.IsToggled;
            Preferences.Set("HideiOSStatusBar", GHApp.HideiOSStatusBar);

            GHApp.DeveloperMode = DeveloperSwitch.IsToggled;
            Preferences.Set("DeveloperMode", GHApp.DeveloperMode);

            /* Overseer settings */
            GHApp.OverseerSendGameContext = OverseerSendContextSwitch.IsToggled;
            Preferences.Set("OverseerSendGameContext", OverseerSendContextSwitch.IsToggled);
            GHApp.OverseerEnableClientTools = OverseerClientToolsSwitch.IsToggled;
            Preferences.Set(GHConstants.OverseerEnableClientToolsKey, OverseerClientToolsSwitch.IsToggled);
            if (OverseerGameActionsGrid.IsVisible && OverseerGameActionsSwitch.IsEnabled)
            {
                GHApp.OverseerEnableGameActions = OverseerGameActionsSwitch.IsToggled;
                Preferences.Set(GHConstants.OverseerEnableGameActionsKey, OverseerGameActionsSwitch.IsToggled);
            }
#if DEBUG
            GHApp.OverseerUseLocalAddress = OverseerLocalAddressSwitch.IsToggled;
            Preferences.Set("OverseerUseLocalAddress", OverseerLocalAddressSwitch.IsToggled);
            if (OverseerLocalAddressSwitch.IsToggled)
            {
                GHApp.LocalOverseerAddress = OverseerLocalAddressEntry.Text;
                Preferences.Set("LocalOverseerAddress", OverseerLocalAddressEntry.Text ?? "");
                GHApp.LocalOverseerUserName = OverseerLocalUserNameEntry.Text;
                securestoreok &= SetSecureCredential(GHConstants.SecureLocalOverseerUserNameKey, OverseerLocalUserNameEntry.Text ?? "");
                GHApp.LocalOverseerPassword = OverseerLocalPasswordEntry.Text;
                securestoreok &= SetSecureCredential(GHConstants.SecureLocalOverseerPasswordKey, OverseerLocalPasswordEntry.Text ?? "");
            }
#endif
            GHApp.DebugLogMessages = LogMessageSwitch.IsToggled;
            Preferences.Set("DebugLogMessages", GHApp.DebugLogMessages);
            GHApp.LowLevelLogging = LowLevelLogSwitch.IsToggled;
            Preferences.Set("LowLevelLogging", GHApp.LowLevelLogging);
            GHApp.ScreenLogging = ScreenLogSwitch.IsToggled;
            Preferences.Set("ScreenLogging", GHApp.ScreenLogging);
            GHApp.IsFrameTimeProfilerOn = FrameProfilerSwitch.IsToggled;
            Preferences.Set("FrameTimeProfiler", GHApp.IsFrameTimeProfilerOn);
            FrameTimeProfiler.IsEnabled = GHApp.IsFrameTimeProfilerOn;
            GHApp.IsFrameMarkerOn = FrameMarkerSwitch.IsToggled;
            Preferences.Set("FrameMarker", GHApp.IsFrameMarkerOn);
            GHApp.DebugPostChannel = DebugPostChannelSwitch.IsToggled;
            Preferences.Set("DebugPostChannel", GHApp.DebugPostChannel);
            GHApp.TournamentMode = TournamentSwitch.IsToggled;
            Preferences.Set("TournamentMode", GHApp.TournamentMode);

            Preferences.Set("DefaultMapNoClipMode", !YesClipNormalSwitch.IsToggled);

            if (DisableWindowsKeyGrid.IsVisible && DisableWindowsKeySwitch.IsEnabled)
            {
                GHApp.DisableWindowsKey = DisableWindowsKeySwitch.IsToggled;
                Preferences.Set("DisableWindowsKey", DisableWindowsKeySwitch.IsToggled);
            }

            if (AllowOptionKeysGrid.IsVisible && AllowOptionKeysSwitch.IsEnabled)
            {
                GHApp.AllowOptionKeys = AllowOptionKeysSwitch.IsToggled;
                Preferences.Set("AllowOptionKeys", AllowOptionKeysSwitch.IsToggled);
            }

            GHApp.DefaultVIKeys = DefaultVIKeysSwitch.IsToggled;
            Preferences.Set("DefaultVIKeys", DefaultVIKeysSwitch.IsToggled);

            GHApp.ShowKeyboardShortcuts = ShowKeyboardShortcutsSwitch.IsToggled;
            Preferences.Set("ShowKeyboardShortcuts", ShowKeyboardShortcutsSwitch.IsToggled);

            SaveGamepadSettings();
            
            GHApp.UseSingleMoreCommandsPage = UseSingleMoreCommandsPageSwitch.IsToggled;
            Preferences.Set("UseSingleMoreCommandsPage", UseSingleMoreCommandsPageSwitch.IsToggled);

            GHApp.ShowSkillContextButton = ShowSkillContextButtonSwitch.IsToggled;
            Preferences.Set("ShowSkillContextButton", ShowSkillContextButtonSwitch.IsToggled);

            GHApp.ShowPolearmContextButton = ShowPolearmContextButtonSwitch.IsToggled;
            Preferences.Set("ShowPolearmContextButton", ShowPolearmContextButtonSwitch.IsToggled);

            GHApp.EquipmentFlipAnimation = EquipmentFlipAnimationSwitch.IsToggled;
            Preferences.Set("EquipmentFlipAnimation", EquipmentFlipAnimationSwitch.IsToggled);

            GHApp.ShowEquipmentIcons = ShowEquipmentIconsSwitch.IsToggled;
            Preferences.Set("ShowEquipmentIcons", ShowEquipmentIconsSwitch.IsToggled);

#if GNH_MAUI
            Microsoft.Maui.Controls.Picker[] simplePickers = new Microsoft.Maui.Controls.Picker[6] 
#else
            Xamarin.Forms.Picker[] simplePickers = new Xamarin.Forms.Picker[6]
#endif
            {
                    SimpleCommandBarButton1Picker,
                    SimpleCommandBarButton2Picker,
                    SimpleCommandBarButton3Picker,
                    SimpleCommandBarButton4Picker,
                    SimpleCommandBarButton5Picker,
                    SimpleCommandBarButton6Picker,
            };
#if GNH_MAUI
            Microsoft.Maui.Controls.Picker[] fullPickers = new Microsoft.Maui.Controls.Picker[13] 
#else
            Xamarin.Forms.Picker[] fullPickers = new Xamarin.Forms.Picker[13]
#endif
            {
                    FullCommandBarButton1Picker,
                    FullCommandBarButton2Picker,
                    FullCommandBarButton3Picker,
                    FullCommandBarButton4Picker,
                    FullCommandBarButton5Picker,
                    FullCommandBarButton6Picker,
                    FullCommandBarButton7Picker,
                    FullCommandBarButton8Picker,
                    FullCommandBarButton9Picker,
                    FullCommandBarButton10Picker,
                    FullCommandBarButton11Picker,
                    FullCommandBarButton12Picker,
                    FullCommandBarButton13Picker,
            };
            for (int i = 0; i < 6; i++)
            {
#if GNH_MAUI
                Microsoft.Maui.Controls.Picker targetPicker = simplePickers[i];
#else
                Xamarin.Forms.Picker targetPicker = simplePickers[i];
#endif
                string keystr = "SimpleUILayoutCommandButton" + (i + 1);
                if (targetPicker.SelectedIndex < 0 || targetPicker.SelectedIndex >= GHApp.SelectableShortcutButtons.Count)
                {
                    if (Preferences.ContainsKey(keystr))
                        Preferences.Remove(keystr);
                }
                else
                {
                    Preferences.Set(keystr, GHApp.SelectableShortcutButtons[targetPicker.SelectedIndex].GHCommand);
                    if (_gamePage != null)
                        _gamePage.SetSimpleLayoutCommandButton(i, targetPicker.SelectedIndex);
                }
            }
            for (int i = 0; i < 13; i++)
            {
#if GNH_MAUI
                Microsoft.Maui.Controls.Picker targetPicker = fullPickers[i]; 
#else
                Xamarin.Forms.Picker targetPicker = fullPickers[i];
#endif
                string keystr = "FullUILayoutCommandButton" + (i + 1);
                if (targetPicker.SelectedIndex < 0 || targetPicker.SelectedIndex >= GHApp.SelectableShortcutButtons.Count)
                {
                    if (Preferences.ContainsKey(keystr))
                        Preferences.Remove(keystr);
                }
                else
                {
                    Preferences.Set(keystr, GHApp.SelectableShortcutButtons[targetPicker.SelectedIndex].GHCommand);
                    if (_gamePage != null)
                        _gamePage.SetFullLayoutCommandButton(i, targetPicker.SelectedIndex);
                }
            }

            GHApp.InitializeMoreCommandButtons(SimpleCmdLayoutSwitch.IsToggled);
            if (_gamePage != null)
            {
                _gamePage.UseSimpleCmdLayout = SimpleCmdLayoutSwitch.IsToggled;
                _gamePage.MoreCmdPage = 1;
            }
            Preferences.Set("UseSimpleCmdLayout", SimpleCmdLayoutSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowAltZoomButton = ShowAltZoomButtonSwitch.IsToggled;
            Preferences.Set("ShowAltZoomButton", ShowAltZoomButtonSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowTravelModeButton = ShowTravelModeButtonSwitch.IsToggled;
            Preferences.Set("ShowTravelModeButton", ShowTravelModeButtonSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowAutoDigButton = ShowAutoDigButtonSwitch.IsToggled;
            Preferences.Set("ShowAutoDigButton", ShowAutoDigButtonSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ShowIgnoreStoppingButton = ShowIgnoreStoppingButtonSwitch.IsToggled;
            Preferences.Set("ShowIgnoreStoppingButton", ShowIgnoreStoppingButtonSwitch.IsToggled);

            bool oldDarkMode = GHApp.DarkMode;
            Preferences.Set("DarkMode", DarkModeSwitch.IsToggled);
            if (oldDarkMode != DarkModeSwitch.IsToggled)
            {
                GHApp.DarkMode = DarkModeSwitch.IsToggled;
                UpdateDarkModeOnAllPages(DarkModeSwitch.IsToggled);
            }

            GHApp.SilentMode = SilentModeSwitch.IsToggled;
            Preferences.Set("SilentMode", GHApp.SilentMode);

            if(WindowedModeStackLayout.IsVisible && WindowedModeSwitch.IsEnabled)
            {
                /* Do not update GHApp.WindowedMode, because it needs a restart */
                Preferences.Set("WindowedMode", WindowedModeSwitch.IsToggled);
            }

            if (Edge2EdgeStackLayout.IsVisible && Edge2EdgeSwitch.IsEnabled)
            {
                /* Do not update GHApp.Edge2Edge, because it needs a restart */
                Preferences.Set("Edge2Edge", Edge2EdgeSwitch.IsToggled);
                //UpdateEdge2EdgeOnAllPages(Edge2EdgeSwitch.IsToggled);
            }

            if (AvoidRoundedCornersGrid.IsVisible && AvoidRoundedCornersSwitch.IsEnabled)
            {
                GHApp.AvoidRoundedCorners = AvoidRoundedCornersSwitch.IsToggled;
                Preferences.Set("AvoidRoundedCorners", AvoidRoundedCornersSwitch.IsToggled);
            }


            float generalVolume = (float)GeneralVolumeSlider.Value;
            float musicVolume = (float)MusicVolumeSlider.Value;
            float ambientVolume = (float)AmbientVolumeSlider.Value;
            float dialogueVolume = (float)DialogueVolumeSlider.Value;
            float effectsVolume = (float)EffectsVolumeSlider.Value;
            float uiVolume = (float)UIVolumeSlider.Value;

            Preferences.Set("GeneralVolume", generalVolume);
            Preferences.Set("MusicVolume", musicVolume);
            Preferences.Set("AmbientVolume", ambientVolume);
            Preferences.Set("DialogueVolume", dialogueVolume);
            Preferences.Set("EffectsVolume", effectsVolume);
            Preferences.Set("UIVolume", uiVolume);

            ////if (!GHApp.IsMuted)
            //    GHApp.FmodService?.AdjustVolumes((float)GeneralVolumeSlider.Value, (float)MusicVolumeSlider.Value, (float)AmbientVolumeSlider.Value, (float)DialogueVolumeSlider.Value, (float)EffectsVolumeSlider.Value, (float)UIVolumeSlider.Value);

            /* Adjust first UI volumes */
            GHApp.FmodService?.AdjustUIVolumes(generalVolume, musicVolume, uiVolume);
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                /* Game is ongoing, so ask GHGame to handle this */
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetVolume, generalVolume, musicVolume, ambientVolume, dialogueVolume, effectsVolume, uiVolume));
            }
            else
            {
                /* Adjust directly, since there's no game thread */
                GHApp.FmodService?.AdjustGameVolumes(generalVolume, musicVolume, ambientVolume, dialogueVolume, effectsVolume, uiVolume);
            }

            int res = GHConstants.DefaultMessageRows, tryres = 0;
            string str = MessageLengthPicker.SelectedItem == null ? res.ToString() : MessageLengthPicker.SelectedItem.ToString();
            if (int.TryParse(str, out tryres))
                res = tryres;

            if (res > 0)
            {
                if (_gamePage != null)
                    _gamePage.NumDisplayedMessages = res;
                Preferences.Set("NumDisplayedMessages", res);
            }

            if (_gamePage != null)
                _gamePage.ForceAllMessages = ForceMaxMessageSwitch.IsToggled;

            res = GHConstants.DefaultPetRows;
            tryres = 0;
            str = PetRowPicker.SelectedItem == null ? res.ToString() : PetRowPicker.SelectedItem.ToString();
            if (str.Length >= 3 && str.Substring(0, 3) == "Max")
                res = 99;
            else if (int.TryParse(str, out tryres))
                res = tryres;

            if (res > 0)
            {
                if (_gamePage != null)
                    _gamePage.NumDisplayedPetRows = res;
                Preferences.Set("NumDisplayedPetRows", res);
            }

            bool unloadbanks = false;
            bool loadbanks = false;
            bool setupfiles = false;

            GetBankLoadingVariables(out unloadbanks, out setupfiles, out loadbanks);

            GHApp.LoadBanks = SoundBankSwitch.IsToggled;
            Preferences.Set("LoadSoundBanks", SoundBankSwitch.IsToggled);

            GHApp.CrashInfoWarnings = CrashInfoWarningsSwitch.IsToggled;
            Preferences.Set("CrashInfoWarnings", CrashInfoWarningsSwitch.IsToggled);

            GHApp.UseHTMLDumpLogs = HTMLDumpLogSwitch.IsToggled;
            Preferences.Set("UseHTMLDumpLogs", HTMLDumpLogSwitch.IsToggled);

            GHApp.UseSingleDumpLog = SingleDumpLogSwitch.IsToggled;
            Preferences.Set("UseSingleDumpLog", SingleDumpLogSwitch.IsToggled);

            GHApp.ReadStreamingBankToMemory = StreamingBankToMemorySwitch.IsToggled;
            Preferences.Set("ReadStreamingBankToMemory", StreamingBankToMemorySwitch.IsToggled);

            GHApp.CopyStreamingBankToDisk = StreamingBankToDiskSwitch.IsToggled;
            Preferences.Set("CopyStreamingBankToDisk", StreamingBankToDiskSwitch.IsToggled);

            if (_mainPage != null)
                _mainPage.PlayCarouselView();

            if (unloadbanks && GHApp.FmodService != null)
            {
                try
                {
                    GHApp.FmodService.ReleaseAllUISoundInstances();
                    GHApp.FmodService.ReleaseAllGameSoundInstances(); /* Needs to be done immediately, so hopefully no conflict with the game thread */
                    GHApp.FmodService.ResetGameState();
                    GHApp.FmodService.UnloadBanks(sound_bank_loading_type.Master);
                    GHApp.FmodService.UnloadBanks(sound_bank_loading_type.Preliminary);
                    if(_gamePage != null)
                    {
                        GHApp.FmodService.UnloadBanks(sound_bank_loading_type.Music);
                        GHApp.FmodService.UnloadBanks(sound_bank_loading_type.Game);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }

            if (setupfiles)
            {
                try
                {
                    await GHApp.GnollHackService.InitializeFilesInSettings(GHApp.CurrentSettings);
                }
                catch (Exception ex)
                {
                    await AppUtils.DisplayMessageBox(this, "Secrets Initialization Failed", "Initializing secrets failed: " + ex.Message, "OK");
                }
                await GHApp.SetSoundBanksUpForLoading();
            }

            if (loadbanks)
            {
                try
                {
                    GHApp.FmodService.LoadBanks(sound_bank_loading_type.Master);
                    GHApp.FmodService.LoadBanks(sound_bank_loading_type.Preliminary);
                    if(_gamePage != null)
                    {
                        GHApp.FmodService.LoadBanks(sound_bank_loading_type.Music);
                        GHApp.FmodService.LoadBanks(sound_bank_loading_type.Game);
                    }
                    if (_gamePage == null)
                    {
                        AppUtils.PlayMainScreenMusic();
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }

            if (_gamePage != null)
                _gamePage.ShowExtendedStatusBar = ShowExtendedStatusBarSwitch.IsToggled;

            if (_gamePage != null)
                _gamePage.LighterDarkening = LighterDarkeningSwitch.IsToggled;
            Preferences.Set("LighterDarkening", LighterDarkeningSwitch.IsToggled);

            if (_gamePage != null)
                _gamePage.ColoredXRayVision = ColoredXRayVisionSwitch.IsToggled;
            Preferences.Set("ColoredXRayVision", ColoredXRayVisionSwitch.IsToggled);

            if (AlternativeDrawingStackLayout.IsVisible)
            {
                if (_gamePage != null)
                    _gamePage.AlternativeLayerDrawing = AlternativeLayerDrawingSwitch.IsToggled;
                Preferences.Set("AlternativeLayerDrawing", AlternativeLayerDrawingSwitch.IsToggled);
            }

            if (SaveStylePicker.SelectedIndex > -1)
            {
                GHApp.AppSwitchSaveStyle = SaveStylePicker.SelectedIndex;
                Preferences.Set("AppSwitchSaveStyle", SaveStylePicker.SelectedIndex);
            }

            if (_mainPage != null)
            {
                _mainPage.UpdateLayout();
                await _mainPage.StartGeneralTimerAsync(); /* Just in case something's changed */
            }

            if (_gameMenuPage != null)
                _gameMenuPage.UpdateLayout();

            if(_gamePage != null)
                _gamePage.UpdateButtonAndUISizes();

            /* Reported last, once every credential has been written, and through
               MessagePopup rather than PopupGrid: this one has to be acknowledged, because
               the page closes as soon as this method returns and a non-blocking overlay
               would vanish with it before the player had read it. */
            if (!securestoreok)
            {
                await ShowMessagePopupAsync("Credentials Not Saved",
                    "This device's secure credential store is unavailable, so the credentials could not be saved. They work for this session, but will have to be entered again the next time GnollHack is started."
                    + (string.IsNullOrEmpty(GHSecureStore.LastError) ? "" : Environment.NewLine + Environment.NewLine + "Error: " + GHSecureStore.LastError),
                    "OK", null, GHColors.BrighterRed);
            }
        }

        /* A blank field over a credential that could not be read at startup keeps the stored value,
           and after a timeout no write waits on the store again */
        private static bool SetSecureCredential(string key, string value)
        {
            if (string.IsNullOrEmpty(value) && GHApp.IsSecureCredentialNotLoaded(key))
                return true;
            if (GHSecureStore.HasTimedOut)
                return false;
            return GHSecureStore.Set(key, value);
        }

        private void SetInitialValues()
        {
            int cursor = 0, graphics = 0, gridopacity = 0, savestyle = 0, maprefresh = -1, msgnum = 0, petrows = 0;
            bool mem = false, fps = false, zoom = false, battery = false, lowdiskspace = true, showrecording = true, autoupload = false, gpu = GHApp.IsGPUDefault, disableauxgpu = false, platformloop = false, mipmap = false, simplecmdlayout = GHConstants.DefaultSimpleCmdLayout, showaltzoom = !GHConstants.DefaultSimpleCmdLayout, showtravelmode = !GHConstants.DefaultSimpleCmdLayout, showautodig = false, showignore = false, darkmode = false, windowedmode = false, edge2edge = false, bank = true, navbar = GHConstants.DefaultHideNavigation, statusbar = GHConstants.DefaultHideStatusBar;
            bool allowbones = true, allowpet = true, emptywishisnothing = true, doubleclick = GHApp.IsDesktop, getpositionarrows = false, recordgame = false, gzip = GHConstants.GZipIsDefaultReplayCompression, lighterdarkening = true, xrayvision = true, accuratedrawing = GHConstants.DefaultAlternativeLayerDrawing, html = GHConstants.DefaultHTMLDumpLogs, singledumplog = GHConstants.DefaultUseSingleDumpLog, streamingbanktomemory = false, streamingbanktodisk = false, wallends = GHConstants.DefaultDrawWallEnds;
            bool itemtwinkles = GHConstants.DefaultItemTwinkles;
            GHAnimationSpeed animationspeed = GHMapFps.DefaultAnimationSpeed;
            bool damageflash = GHHealthEffects.DefaultDamageFlash;
            bool criticalhealthglow = GHHealthEffects.DefaultCriticalHealthGlow;
            bool criticalstatusglow = GHHealthEffects.DefaultCriticalStatusGlow;
            bool orbeffects = GHHealthEffects.DefaultOrbEffects;
            bool breatheanimations = GHConstants.DefaultBreatheAnimations; //, put2bag = GHConstants.DefaultShowPickNStashContextCommand, prevwep = GHConstants.DefaultShowPrevWepContextCommand;
            bool devmode = GHConstants.DefaultDeveloperMode, logmessages = GHConstants.DefaultLogMessages, lowlevellogging = false, screenlogging = false, frameprofiler = false, framemarker = false, debugpostchannel = GHConstants.DefaultDebugPostChannel, tournament = false, hpbars = false, nhstatusbarclassic = GHConstants.IsDefaultStatusBarClassic, desktopstatusbar = false, rightaligned2ndrow = false, showscore = false, showxp = false, desktopbuttons = false, menufadeeffects = false, menuhighfilterquality = true, menuhighlightedkeys = false, pets = true, orbs = true, orbmaxhp = false, orbmaxmana = false, mapgrid = false, playermark = false, monstertargeting = false, walkarrows = true;
            bool forcemaxmsg = false, showexstatus = false, noclipmode = GHConstants.DefaultMapNoClipMode, silentmode = false, characterclickaction = false, metricsystem = false, diceasranges = true, damageformula = false, wornshowsequipment = true, autodig = false, ignorestopping = false;
            bool postgamestatus = GHConstants.DefaultPosting, postxlog = GHConstants.DefaultPosting, postreplays = GHConstants.DefaultPosting, postbones = GHConstants.DefaultPosting, boneslistisblack = false, showkeyboardshortcuts = false, singlecmdpage = false, skillbutton = false, polearmbutton = false, equipmentflipanimation = true, showequipmenticons = true;
#if !SENTRY
            bool postdiagnostics = GHConstants.DefaultPosting;
#endif
            bool longermsghistory = false, hidemsghistory = false, xlog_release_account = false, forcepostbones = false, fixrects = false, fixvertical = true, runtimeeffects = GHConstants.DefaultRuntimeEffects, tilebatching = GHConstants.DefaultTileBatching, textblobcaching = GHConstants.DefaultTextBlobCaching, surfaceview = GHApp.IsUseSurfaceViewDefault, metal = GHApp.IsUseMetalDefault, save_file_tracking = false, disablewindowskey = false, allowoptionkeys = false, defaultvikeys = false;
            bool experimental = GHConstants.EnableExperimentalFeatures;
            bool crashinfowarnings = GHConstants.DefaultCrashInfoWarnings;
            long primarygpucache = -2, secondarygpucache = -2;
            int rightmouse = GHConstants.DefaultRightMouseCommand, middlemouse = GHConstants.DefaultMiddleMouseCommand;
            float screenscale = 0.0f;
            uint screenresolutionwidth = 0, screenresolutionheight = 0, screenresolutionrefreshrate = 0, screenresolutionpriority = 1;
            float generalVolume, musicVolume, ambientVolume, dialogueVolume, effectsVolume, UIVolume;
            string customlink = "";
            string customxlogaccountlink = "";
            string customxlogpostlink = "";
            string customcloudstorage = "";
            string xlog_username = "";
            string xlog_password = "";
            string bones_allowed_users = "";
            string engravequick = "";
            int engraveqstyle = 0;

            int[] cmdidxs = new int[6];
            for (int i = 0; i < 6; i++)
            {
                string keystr = "SimpleUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, true).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                cmdidxs[i] = listselidx;
            }

            int[] fullCmdIdxs = new int[13];
            for (int i = 0; i < 13; i++)
            {
                string keystr = "FullUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, false).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                fullCmdIdxs[i] = listselidx;
            }

            darkmode = GHApp.DarkMode; // Preferences.Get("DarkMode", false);
            windowedmode = Preferences.Get("WindowedMode", false);
            edge2edge = Preferences.Get("Edge2Edge", false);
            silentmode = Preferences.Get("SilentMode", false);
            generalVolume = Preferences.Get("GeneralVolume", GHConstants.DefaultGeneralVolume);
            musicVolume = Preferences.Get("MusicVolume", GHConstants.DefaultMusicVolume);
            ambientVolume = Preferences.Get("AmbientVolume", GHConstants.DefaultAmbientVolume);
            dialogueVolume = Preferences.Get("DialogueVolume", GHConstants.DefaultDialogueVolume);
            effectsVolume = Preferences.Get("EffectsVolume", GHConstants.DefaultEffectsVolume);
            UIVolume = Preferences.Get("UIVolume", GHConstants.DefaultUIVolume);
            navbar = GHApp.HideAndroidNavigationBar;
            statusbar = GHApp.HideiOSStatusBar;
            devmode = GHApp.DeveloperMode;
            logmessages = GHApp.DebugLogMessages;
            lowlevellogging = GHApp.LowLevelLogging;
            screenlogging = GHApp.ScreenLogging;
            frameprofiler = GHApp.IsFrameTimeProfilerOn;
            framemarker = GHApp.IsFrameMarkerOn;
            debugpostchannel = GHApp.DebugPostChannel;
            tournament = GHApp.TournamentMode;
            bank = Preferences.Get("LoadSoundBanks", true);
            crashinfowarnings = GHApp.CrashInfoWarnings;
            html = Preferences.Get("UseHTMLDumpLogs", GHConstants.DefaultHTMLDumpLogs);
            singledumplog = Preferences.Get("UseSingleDumpLog", GHConstants.DefaultUseSingleDumpLog);
            streamingbanktomemory = Preferences.Get("ReadStreamingBankToMemory", GHApp.DefaultStreamingBankToMemory);
            streamingbanktodisk = Preferences.Get("CopyStreamingBankToDisk", GHConstants.DefaultCopyStreamingBankToDisk);
            postgamestatus = Preferences.Get("PostingGameStatus", GHConstants.DefaultPosting);
#if !SENTRY
            postdiagnostics = Preferences.Get("PostingDiagnosticData", GHConstants.DefaultPosting);
#endif
            postxlog = Preferences.Get("PostingXlogEntries", GHConstants.DefaultPosting);
            postreplays = Preferences.Get("PostingReplays", GHConstants.DefaultPosting);
            postbones = Preferences.Get("PostingBonesFiles", GHConstants.DefaultPosting);
            boneslistisblack = Preferences.Get("BonesUserListIsBlack", false);            
            customlink = Preferences.Get("CustomGameStatusLink", "");
            /* Credentials live in the secure store, not in Preferences; GHApp loaded them
               at startup, so take the in-memory values here. */
            customcloudstorage = GHApp.CustomCloudStorageConnectionString ?? "";
            customxlogaccountlink = Preferences.Get("CustomXlogAccountLink", "");
            customxlogpostlink = Preferences.Get("CustomXlogPostLink", "");
            xlog_username = GHApp.XlogUserName ?? "";
            xlog_password = GHApp.XlogPassword ?? "";
            xlog_release_account = Preferences.Get("XlogReleaseAccount", false);
            bones_allowed_users = Preferences.Get("BonesAllowedUsers", "");
            forcepostbones = Preferences.Get("ForcePostBones", false);
            allowbones = Preferences.Get("AllowBones", true);
            emptywishisnothing = Preferences.Get("EmptyWishIsNothing", true);
            doubleclick = Preferences.Get("OkOnDoubleClick", GHApp.IsDesktop);
            bool hoveringetposition = Preferences.Get("HoverInGetPosition", GHApp.IsDesktop);
            bool getpositionlookarrows;
            recordgame = Preferences.Get("RecordGame", false);
            gzip = Preferences.Get("UseGZipForReplays", GHConstants.GZipIsDefaultReplayCompression);
            fixrects = Preferences.Get("FixRects", GHApp.IsFixRectsDefault);
            fixvertical = Preferences.Get("FixFiltering", GHApp.IsFixFilteringDefault);
            runtimeeffects = Preferences.Get("RuntimeEffects", GHConstants.DefaultRuntimeEffects);
            tilebatching = Preferences.Get("UseTileBatching", GHConstants.DefaultTileBatching);
            surfaceview = Preferences.Get("UseSurfaceView", GHApp.IsUseSurfaceViewDefault);
            metal = GHApp.IsMetalRenderingStartupSetting ? Preferences.Get("UseMetal", GHConstants.DefaultUseMetalRenderingMac)
                : Preferences.Get("UseMetal", GHApp.IsUseMetalDefault);
            if (GHApp.IsMetalRenderingForced)
                metal = true;
#if GNH_AVALONIA && MACOS
            if (_metalRenderingAtStartup < 0)
                _metalRenderingAtStartup = metal ? 1 : 0;
#endif
            textblobcaching = Preferences.Get("UseTextBlobCaching", GHConstants.DefaultTextBlobCaching);
            noclipmode = Preferences.Get("DefaultMapNoClipMode", GHConstants.DefaultMapNoClipMode);
            savestyle = Preferences.Get("AppSwitchSaveStyle", GHApp.IsDesktop ? 1 : 0);
            primarygpucache = Preferences.Get("PrimaryGPUCacheLimit", -2L);
            secondarygpucache = Preferences.Get("SecondaryGPUCacheLimit", -2L);
            disableauxgpu = Preferences.Get("DisableAuxiliaryGLCanvas", GHApp.IsDisableAuxGPUDefault);
            platformloop = GHApp.IsPlatformRenderLoopAvailable && Preferences.Get("UsePlatformRenderLoop", GHConstants.IsPlatformRenderLoopDefault);
            screenscale = Math.Min(Preferences.Get("CustomScreenScale", 0.0f), GHApp.MaximumCustomScreenScale);
            screenresolutionwidth = (uint)Preferences.Get("CustomScreenResolutionWidth", 0);
            screenresolutionheight = (uint)Preferences.Get("CustomScreenResolutionHeight", 0);
            screenresolutionrefreshrate = (uint)Preferences.Get("CustomScreenResolutionRefreshRate", 0);
            screenresolutionpriority = (uint)Preferences.Get("CustomScreenResolutionPriority", 1);
            save_file_tracking = GHApp.SaveFileTracking;
            disablewindowskey = Preferences.Get("DisableWindowsKey", false);
            allowoptionkeys = Preferences.Get("AllowOptionKeys", false);
            defaultvikeys = Preferences.Get("DefaultVIKeys", false);
            showkeyboardshortcuts = Preferences.Get("ShowKeyboardShortcuts", GHApp.IsShowKeyboardShortcutsDefault);
            singlecmdpage = Preferences.Get("UseSingleMoreCommandsPage", GHApp.IsDesktop);
            skillbutton = Preferences.Get("ShowSkillContextButton", true);
            polearmbutton = Preferences.Get("ShowPolearmContextButton", GHConstants.DefaultShowPolearmContextButton);
            equipmentflipanimation = Preferences.Get("EquipmentFlipAnimation", true);
            showequipmenticons = Preferences.Get("ShowEquipmentIcons", true);
            maprefresh = GHApp.GetMapRefreshFPSPreference();
            if (_gamePage == null)
            {
                cursor = Preferences.Get("CursorStyle", 1);
                graphics = Preferences.Get("GraphicsStyle", 1);
                mapgrid = Preferences.Get("MapGrid", false);
                gridopacity = Preferences.Get("GridOpacity", 0);
                forcemaxmsg = false; /* Always starts as false */
                ForceMaxMessageSwitch.IsEnabled = false;
                ForceMaxMessageLabel.TextColor = GHColors.Gray;
                showexstatus = false; /* Always starts as false */
                ShowExtendedStatusBarSwitch.IsEnabled = false;
                ShowExtendedStatusBarLabel.TextColor = GHColors.Gray;
                hpbars = Preferences.Get("HitPointBars", false);
                damageflash = Preferences.Get("ShowDamageFlash", GHHealthEffects.DefaultDamageFlash);
                criticalhealthglow = Preferences.Get("CriticalHealthGlow", GHHealthEffects.DefaultCriticalHealthGlow);
                criticalstatusglow = Preferences.Get("CriticalStatusGlow", GHHealthEffects.DefaultCriticalStatusGlow);
                orbeffects = Preferences.Get("ShowOrbEffects", GHHealthEffects.DefaultOrbEffects);
                nhstatusbarclassic = Preferences.Get("ClassicStatusBar", GHConstants.IsDefaultStatusBarClassic);
                desktopstatusbar = Preferences.Get("DesktopStatusBar", GHApp.IsDesktop);
                desktopbuttons = Preferences.Get("DesktopButtons", GHApp.IsDesktop);
                menufadeeffects = Preferences.Get("MenuFadeEffects", GHConstants.AreMenuFadeEffectsDefault);
                menuhighfilterquality = Preferences.Get("MenuHighFilterQuality", GHApp.IsMenuHighFilterQualityDefault);
                menuhighlightedkeys = Preferences.Get("MenuHighlightedKeys", GHApp.IsMenuHighlightedKeysDefault);
                showscore = Preferences.Get("ShowScore", GHApp.IsDesktop);
                showxp = Preferences.Get("ShowXP", GHApp.IsDesktop);
                rightaligned2ndrow = Preferences.Get("RightAligned2ndRow", false);
                pets = Preferences.Get("ShowPets", true);
                orbs = Preferences.Get("ShowOrbs", true);
                orbmaxhp = Preferences.Get("ShowMaxHealthInOrb", false);
                orbmaxmana = Preferences.Get("ShowMaxManaInOrb", false);
                playermark = Preferences.Get("PlayerMark", false);
                monstertargeting = Preferences.Get("MonsterTargeting", false);
                walkarrows = Preferences.Get("WalkArrows", true);
                mem = Preferences.Get("ShowMemory", false);
                fps = Preferences.Get("ShowFPS", false);
                zoom = Preferences.Get("ShowZoom", false);
                battery = Preferences.Get("ShowBattery", false);
                lowdiskspace = Preferences.Get("WarnLowDiskSpace", true);
                showrecording = Preferences.Get("ShowRecording", true);
                autoupload = Preferences.Get("AutoUploadReplays", false);
                mipmap = Preferences.Get("UseMainMipMap", GHApp.IsUseMainMipMapDefault);
                gpu = Preferences.Get("UseMainGLCanvas", GHApp.IsUseMainGPUDefault);
                simplecmdlayout = Preferences.Get("UseSimpleCmdLayout", GHConstants.DefaultSimpleCmdLayout);
                showaltzoom = Preferences.Get("ShowAltZoomButton", !simplecmdlayout);
                showtravelmode = Preferences.Get("ShowTravelModeButton", !simplecmdlayout);
                showautodig = Preferences.Get("ShowAutoDigButton", false);
                showignore = Preferences.Get("ShowIgnoreStoppingButton", false);
                msgnum = Preferences.Get("NumDisplayedMessages", GHConstants.DefaultMessageRows);
                petrows = Preferences.Get("NumDisplayedPetRows", GHConstants.DefaultPetRows);
                lighterdarkening = Preferences.Get("LighterDarkening", GHConstants.DefaultLighterDarkening);
                xrayvision = Preferences.Get("ColoredXRayVision", GHConstants.DefaultColoredXRayVision);
                accuratedrawing = Preferences.Get("AlternativeLayerDrawing", GHConstants.DefaultAlternativeLayerDrawing);
                wallends = Preferences.Get("DrawWallEnds", GHConstants.DefaultDrawWallEnds);
                breatheanimations = Preferences.Get("BreatheAnimations", GHConstants.DefaultBreatheAnimations);
                itemtwinkles = Preferences.Get("ShowItemTwinkles", GHConstants.DefaultItemTwinkles);
                animationspeed = GHApp.GetAnimationSpeedPreference();
                //put2bag = Preferences.Get("ShowPut2BagContextCommand", GHConstants.DefaultShowPickNStashContextCommand);
                //prevwep = Preferences.Get("ShowPrevWepContextCommand", GHConstants.DefaultShowPrevWepContextCommand);
                longermsghistory = GHApp.SavedLongerMessageHistory; // Preferences.Get("LongerMessageHistory", false);
                hidemsghistory = GHApp.SavedHideMessageHistory; // Preferences.Get("HideMessageHistory", false);
                getpositionarrows = Preferences.Get("GetPositionArrows", false);
                getpositionlookarrows = Preferences.Get("GetPositionLookArrows", !GHApp.IsDesktop);
                characterclickaction = Preferences.Get("CharacterClickAction", GHConstants.DefaultCharacterClickAction); /* Default value */
                metricsystem = Preferences.Get("MetricSystem", GHConstants.DefaultMetricSystem); /* Default value */
                diceasranges = Preferences.Get("DiceAsRanges", GHConstants.DefaultDiceAsRanges); /* Default value */
                damageformula = Preferences.Get("DamageFormula", GHConstants.DefaultDamageFormula); /* Default value */
                wornshowsequipment = Preferences.Get("WornShowsEquipment", GHConstants.DefaultWornShowsEquipment); /* Default value */
                autodig = Preferences.Get("AutoDig", GHConstants.DefaultAutoDig); /* Default value */
                ignorestopping = Preferences.Get("IgnoreStopping", GHConstants.DefaultIgnoreStopping); /* Default value */
                allowpet = Preferences.Get("AllowPet", true);
                rightmouse = Preferences.Get("RightMouseCommand", GHConstants.DefaultRightMouseCommand);
                middlemouse = Preferences.Get("MiddleMouseCommand", GHConstants.DefaultMiddleMouseCommand);
                engravequick = Preferences.Get("EngraveQuickText", "");
                engraveqstyle = Preferences.Get("EngraveQuickStyle", 0);
            }
            else
            {
                cursor = (int)_gamePage.CursorStyle;
                graphics = (int)_gamePage.GraphicsStyle;
                gridopacity = (int)_gamePage.GridOpacity;
                //maprefresh = (int)_gamePage.MapRefreshRate;
                mapgrid = _gamePage.MapGrid;
                forcemaxmsg = _gamePage.ForceAllMessages;
                ForceMaxMessageSwitch.IsEnabled = true;
                ForceMaxMessageLabel.TextColor = darkmode ? GHColors.White : GHColors.Black;
                showexstatus = _gamePage.ShowExtendedStatusBar;
                ShowExtendedStatusBarSwitch.IsEnabled = true;
                ShowExtendedStatusBarLabel.TextColor = darkmode ? GHColors.White : GHColors.Black;
                nhstatusbarclassic = _gamePage.ClassicStatusBar;
                desktopstatusbar = _gamePage.DesktopStatusBar;
                desktopbuttons = _gamePage.DesktopButtons;
                menufadeeffects = _gamePage.MenuFadeEffects;
                menuhighfilterquality = _gamePage.MenuHighFilterQuality;
                menuhighlightedkeys = _gamePage.MenuHighlightedKeys;
                showscore = _gamePage.ShowScore;
                showxp = _gamePage.ShowXP;
                rightaligned2ndrow = _gamePage.RightAligned2ndRow;
                hpbars = _gamePage.HitPointBars;
                damageflash = _gamePage.DamageFlash;
                criticalhealthglow = _gamePage.CriticalHealthGlow;
                criticalstatusglow = _gamePage.CriticalStatusGlow;
                orbeffects = _gamePage.ShowOrbEffects;
                pets = _gamePage.ShowPets;
                orbs = _gamePage.ShowOrbs;
                orbmaxhp = _gamePage.ShowMaxHealthInOrb;
                orbmaxmana = _gamePage.ShowMaxManaInOrb;
                playermark = _gamePage.PlayerMark;
                monstertargeting = _gamePage.MonsterTargeting;
                walkarrows = _gamePage.WalkArrows;
                mem = _gamePage.ShowMemory;
                fps = _gamePage.ShowFPS;
                zoom = _gamePage.ShowZoom;
                battery = _gamePage.ShowBattery;
                lowdiskspace = _gamePage.WarnLowDiskSpace;
                showrecording = _gamePage.ShowRecording;
                mipmap = _gamePage.UseMainMipMap;
                gpu = _gamePage.UseMainGLCanvas;
                simplecmdlayout = _gamePage.UseSimpleCmdLayout;
                showaltzoom = _gamePage.ShowAltZoomButton;
                showtravelmode = _gamePage.ShowTravelModeButton;
                showautodig = _gamePage.ShowAutoDigButton;
                showignore = _gamePage.ShowIgnoreStoppingButton;
                msgnum = _gamePage.NumDisplayedMessages;
                petrows = _gamePage.NumDisplayedPetRows;
                lighterdarkening = _gamePage.LighterDarkening;
                xrayvision = _gamePage.ColoredXRayVision;
                accuratedrawing = _gamePage.AlternativeLayerDrawing;
                wallends = _gamePage.DrawWallEnds;
                breatheanimations = _gamePage.BreatheAnimations;
                itemtwinkles = _gamePage.ItemTwinkles;
                animationspeed = _gamePage.AnimationSpeed;
                //put2bag = _gamePage.ShowPut2BagContextCommand;
                //prevwep = _gamePage.ShowPrevWepContextCommand;
                longermsghistory = _gamePage.LongerMessageHistory;
                hidemsghistory = _gamePage.HideMessageHistory;
                getpositionarrows = GHApp.GetPositionArrows; /* Not mirrored, but there is an iflag */
                getpositionlookarrows = GHApp.GetPositionLookArrows; /* Not mirrored, but there is an iflag */
                characterclickaction = GHApp.MirroredCharacterClickAction; // _gamePage.GetCharacterClickAction(); /* Value of the option in the (saved) game */
                metricsystem = GHApp.MirroredMetricSystem;
                diceasranges = GHApp.MirroredDiceAsRanges;
                damageformula = GHApp.MirroredDamageFormula;
                wornshowsequipment = GHApp.MirroredWornShowsEquipment;
                autodig = GHApp.MirroredAutoDig;
                ignorestopping = GHApp.MirroredIgnoreStopping;
                allowpet = GHApp.AllowPet;
                rightmouse = GHApp.MirroredRightMouseCommand; //_gamePage.GetRightMouseCommand();
                middlemouse = GHApp.MirroredMiddleMouseCommand; //_gamePage.GetMiddleMouseCommand();
                engravequick = GHApp.MirroredEngraveQuickText;
                engraveqstyle = GHApp.MirroredEngraveQuickStyle;
            }

            CursorPicker.SelectedIndex = cursor;
            GraphicsPicker.SelectedIndex = graphics;
            GridOpacityPicker.SelectedIndex = gridopacity;
            //RefreshRatePicker.SelectedIndex = Math.Min(RefreshRatePicker.Items.Count - 1, maprefresh);
            SelectMapRefreshRateItem(maprefresh);
            _pickedAnimationSpeed = animationspeed;
            UpdateAnimationSpeedItems();

            if (ScreenScalePicker.ItemsSource != null)
            {
                for (int i = 0; i < ScreenScalePicker.ItemsSource.Count; i++)
                {
                    object o = ScreenScalePicker.ItemsSource[i];
                    if (o is ScreenScaleItem)
                    {
                        if (((ScreenScaleItem)o).Value == screenscale)
                        {
                            ScreenScalePicker.SelectedIndex = i;
                            break;
                        }
                    }
                }
            }
            SelectMenuTextSizeItem();

            if (ScreenResolutionGrid.IsVisible && ScreenResolutionPicker.ItemsSource != null && ScreenResolutionPicker.ItemsSource.Count > 0)
            {
                if (ScreenResolutionPicker.ItemsSource.Count == 1 || screenresolutionpriority == 2)
                {
                    ScreenResolutionPicker.SelectedIndex = 0;
                }
                else if (GHApp.RecommendedScreenResolution != null && screenresolutionpriority == 1 && ScreenResolutionPicker.ItemsSource.Count >= 2 && (ScreenResolutionPicker.ItemsSource[1] as ScreenResolutionItem)?.ListPriority == 1)
                {
                    ScreenResolutionPicker.SelectedIndex = 1;
                }
                else
                {
                    for (int i = 0; i < ScreenResolutionPicker.ItemsSource.Count; i++)
                    {
                        ScreenResolutionItem item = ScreenResolutionPicker.ItemsSource[i] as ScreenResolutionItem;
                        if (item != null)
                        {
                            if (item.Width == screenresolutionwidth && item.Height == screenresolutionheight && item.RefreshRate == screenresolutionrefreshrate)
                            {
                                ScreenResolutionPicker.SelectedIndex = i;
                                break;
                            }
                        }
                    }
                    if (ScreenResolutionPicker.SelectedIndex < 0)
                        ScreenResolutionPicker.SelectedIndex = 0;
                }
            }

            SaveStylePicker.SelectedIndex = savestyle;
            GridSwitch.IsToggled = mapgrid;
            HitPointBarSwitch.IsToggled = hpbars;
            DamageFlashSwitch.IsToggled = damageflash;
            CriticalHealthGlowSwitch.IsToggled = criticalhealthglow;
            CriticalStatusGlowSwitch.IsToggled = criticalstatusglow;
            OrbEffectsSwitch.IsToggled = orbeffects;
            ClassicStatusBarSwitch.IsToggled = nhstatusbarclassic;
            DesktopStatusBarSwitch.IsToggled = desktopstatusbar;
            ShowScoreSwitch.IsToggled = showscore;
            ShowXPSwitch.IsToggled = showxp;
            RightAligned2ndRowSwitch.IsToggled = rightaligned2ndrow;
            DesktopButtonsSwitch.IsToggled = desktopbuttons;
            if (GHApp.IsiOS || GHApp.IsWindows)
            {
                MenuFadeEffectsGrid.IsVisible = false;
                MenuFadeEffectsSwitch.IsEnabled = false;
                MenuFadeEffectsLabel.TextColor = GHColors.Gray;
            }
            else
            {
                MenuFadeEffectsSwitch.IsToggled = menufadeeffects;
            }
            MenuHighFilterQualitySwitch.IsToggled = menuhighfilterquality;
            MenuHighlightedKeysSwitch.IsToggled = menuhighlightedkeys;
            PetSwitch.IsToggled = pets;
            OrbSwitch.IsToggled = orbs;
            MaxHealthInOrbSwitch.IsToggled = orbmaxhp;
            MaxManaInOrbSwitch.IsToggled = orbmaxmana;
            PlayerMarkSwitch.IsToggled = playermark;
            MonsterTargetingSwitch.IsToggled = monstertargeting;
            WalkArrowSwitch.IsToggled = walkarrows;
            YesClipNormalSwitch.IsToggled = !noclipmode;
            MemorySwitch.IsToggled = mem;
            FPSSwitch.IsToggled = fps;
            ZoomSwitch.IsToggled = zoom;
            BatterySwitch.IsToggled = battery;
            WarnLowDiskSpaceSwitch.IsToggled = lowdiskspace;
            ShowRecordingSwitch.IsToggled = showrecording;
            AutoUploadReplaysSwitch.IsToggled = autoupload;
            DisableAuxGPUSwitch.IsToggled = disableauxgpu;
            RuntimeEffectsSwitch.IsToggled = runtimeeffects;
            TileBatchingSwitch.IsToggled = tilebatching;
            SurfaceViewSwitch.IsToggled = surfaceview;
            MetalSwitch.IsToggled = metal;
            TextBlobCachingSwitch.IsToggled = textblobcaching;
            PlatformRenderLoopSwitch.IsToggled = platformloop;
            FixRectsSwitch.IsToggled = fixrects;
            FixVerticalSwitch.IsToggled = fixvertical;
            MipMapSwitch.IsToggled = mipmap;
            if (!GHApp.IsMaui)
            {
                MipMapGrid.IsVisible = false;
                /* The blob cache exists only in the MAUI build; see GHSkiaFontPaint */
                TextBlobCachingGrid.IsVisible = false;
            }
            if (GHApp.IsGPUAvailable)
            {
                GPUSwitch.IsToggled = gpu;
                DisableAuxGPUSwitch.IsEnabled = gpu;
                DisableAuxGPULabel.TextColor = gpu ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
                //FixRectsSwitch.IsEnabled = gpu;
                //FixRectsLabel.TextColor = gpu ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
                MipMapSwitch.IsEnabled = gpu;
                MipMapLabel.TextColor = gpu ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
                RuntimeEffectsSwitch.IsEnabled = gpu && experimental; /* Currently experimental so disabled unless experimental is true to avoid setting the setting value before the feature is fully developed */
                RuntimeEffectsLabel.TextColor = gpu && experimental ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
                SurfaceViewSwitch.IsEnabled = gpu && _gamePage == null; /* The map's GL view is created with the game page */
                SurfaceViewLabel.TextColor = gpu && _gamePage == null ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
                /* The GL views are created with the game page; on macOS the setting is read at startup */
                bool metalEnabled = GHApp.IsMetalRenderingStartupSetting || (gpu && _gamePage == null && !GHApp.IsMetalRenderingForced);
                MetalSwitch.IsEnabled = metalEnabled;
                MetalLabel.TextColor = metalEnabled ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            }
            else
            {
                GPUSwitch.IsToggled = false;
                GPUSwitch.IsEnabled = false;
                GPULabel.IsEnabled = false;
                GPULabel.TextColor = GHColors.Gray;

                //FixRectsSwitch.IsEnabled = false;
                //FixRectsLabel.TextColor = GHColors.Gray;

                DisableAuxGPUSwitch.IsEnabled = false;
                DisableAuxGPULabel.TextColor = GHColors.Gray;

                MipMapSwitch.IsEnabled = false;
                MipMapLabel.TextColor = GHColors.Gray;
                RuntimeEffectsSwitch.IsEnabled = false;
                RuntimeEffectsLabel.TextColor = GHColors.Gray;
                SurfaceViewSwitch.IsEnabled = false;
                SurfaceViewLabel.TextColor = GHColors.Gray;
                MetalSwitch.IsEnabled = GHApp.IsMetalRenderingStartupSetting;
                MetalLabel.TextColor = GHApp.IsMetalRenderingStartupSetting ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            }
            SimpleCmdLayoutSwitch.IsToggled = simplecmdlayout;
            ShowAltZoomButtonSwitch.IsToggled = showaltzoom;
            ShowTravelModeButtonSwitch.IsToggled = showtravelmode;
            ShowAutoDigButtonSwitch.IsToggled = showautodig;
            ShowIgnoreStoppingButtonSwitch.IsToggled = showignore;
            DarkModeSwitch.IsToggled = darkmode;
            SilentModeSwitch.IsToggled = silentmode;
            WindowedModeSwitch.IsToggled = windowedmode;
            Edge2EdgeSwitch.IsToggled = edge2edge;
            if (!GHApp.IsDesktop || GHApp.IsFullScreenForced)
            {
                WindowedModeSwitch.IsEnabled = false;
                WindowedModeLabel.IsEnabled = false;
                WindowedModeLabel.TextColor = GHColors.Gray;
                WindowedModeStackLayout.IsVisible = false;
            }
            if (GHApp.IsDesktop) /* Disabled until works on Android */
            {
                Edge2EdgeSwitch.IsEnabled = false;
                Edge2EdgeLabel.IsEnabled = false;
                Edge2EdgeLabel.TextColor = GHColors.Gray;
                Edge2EdgeStackLayout.IsVisible = false;
            }

            AvoidRoundedCornersSwitch.IsToggled = GHApp.AvoidRoundedCorners;
            if (!GHApp.IsAndroid && !GHScreenCorners.TryGetDisplayCornerInfo(this, out _))
            {
                AvoidRoundedCornersSwitch.IsEnabled = false;
                AvoidRoundedCornersLabel.IsEnabled = false;
                AvoidRoundedCornersLabel.TextColor = GHColors.Gray;
                AvoidRoundedCornersGrid.IsVisible = false;
            }

            NavBarSwitch.IsToggled = navbar;
            if (!GHApp.IsAndroid)
            {
                NavBarSwitch.IsEnabled = false;
                NavBarLabel.IsEnabled = false;
                NavBarLabel.TextColor = GHColors.Gray;
                NavBarStackLayout.IsVisible = false;
            }
            StatusBarSwitch.IsToggled = statusbar;
            if (!GHApp.IsiOS)
            {
                StatusBarSwitch.IsEnabled = false;
                StatusBarLabel.IsEnabled = false;
                StatusBarLabel.TextColor = GHColors.Gray;
                StatusBarStackLayout.IsVisible = false;
            }
            /* Overseer switches */
            OverseerSendContextSwitch.IsToggled = GHApp.OverseerSendGameContext;
            OverseerClientToolsSwitch.IsToggled = GHApp.OverseerEnableClientTools;
            if (OverseerGameActionsGrid.IsVisible)
            {
                OverseerGameActionsSwitch.IsToggled = GHApp.OverseerEnableGameActions;
                /* Game Actions is not active yet, make it disabled in code-behind */
                OverseerGameActionsSwitch.IsEnabled = false;
                OverseerGameActionsLabel.TextColor = GHColors.Gray;
            }
            /* AI consent state */
            UpdateConsentLabel(GHApp.OverseerTermsAcceptedVersion);
#if DEBUG
            OverseerLocalAddressGrid.IsVisible = true;
            OverseerLocalAddressEntryGrid.IsVisible = true;
            OverseerLocalUserNameGrid.IsVisible = true;
            OverseerLocalPasswordGrid.IsVisible = true;
            OverseerLocalAddressSwitch.IsToggled = GHApp.OverseerUseLocalAddress;
            OverseerLocalAddressEntry.Text = GHApp.LocalOverseerAddress ?? "";
            OverseerLocalUserNameEntry.Text = GHApp.LocalOverseerUserName ?? "";
            OverseerLocalPasswordEntry.Text = GHApp.LocalOverseerPassword ?? "";
            UpdateLocalAddressEntryEnabled(GHApp.OverseerUseLocalAddress);
#else
            OverseerLocalAddressGrid.IsVisible = false;
            OverseerLocalAddressEntryGrid.IsVisible = false;
            OverseerLocalUserNameGrid.IsVisible = false;
            OverseerLocalPasswordGrid.IsVisible = false;
#endif

            DeveloperSwitch.IsToggled = devmode;
            if (devmode)
            {
                LogMessageSwitch.IsToggled = logmessages;
                LowLevelLogSwitch.IsToggled = lowlevellogging;
                ScreenLogSwitch.IsToggled = screenlogging;
                FrameProfilerSwitch.IsToggled = frameprofiler;
                FrameMarkerSwitch.IsToggled = framemarker;
                DebugPostChannelSwitch.IsToggled = debugpostchannel;
            }
            else
            {
                LogMessageSwitch.IsToggled = false;
                LogMessageSwitch.IsEnabled = false;
                LogMessageLabel.IsEnabled = false;
                LogMessageLabel.TextColor = GHColors.Gray;
                LowLevelLogSwitch.IsToggled = false;
                LowLevelLogSwitch.IsEnabled = false;
                LowLevelLogLabel.IsEnabled = false;
                LowLevelLogLabel.TextColor = GHColors.Gray;
                ScreenLogSwitch.IsToggled = false;
                ScreenLogSwitch.IsEnabled = false;
                ScreenLogLabel.IsEnabled = false;
                ScreenLogLabel.TextColor = GHColors.Gray;
                FrameProfilerSwitch.IsToggled = false;
                FrameProfilerSwitch.IsEnabled = false;
                FrameProfilerLabel.IsEnabled = false;
                FrameProfilerLabel.TextColor = GHColors.Gray;
                FrameMarkerSwitch.IsToggled = false;
                FrameMarkerSwitch.IsEnabled = false;
                FrameMarkerLabel.IsEnabled = false;
                FrameMarkerLabel.TextColor = GHColors.Gray;
                DebugPostChannelSwitch.IsToggled = false;
                DebugPostChannelSwitch.IsEnabled = false;
                DebugPostChannelLabel.IsEnabled = false;
                DebugPostChannelLabel.TextColor = GHColors.Gray;
            }

            TournamentSwitch.IsToggled = tournament;
            if (_gamePage != null) /* Cannot turn on or off in the middle of the game */
            {
                TournamentSwitch.IsEnabled = false;
                TournamentLabel.TextColor = GHColors.Gray;
            }
            SoundBankSwitch.IsToggled = bank;
            CrashInfoWarningsSwitch.IsToggled = crashinfowarnings;
            if (!GHApp.IsAndroid)
                CrashInfoWarningsGrid.IsVisible = false;
            SingleDumpLogSwitch.IsToggled = singledumplog;
            HTMLDumpLogSwitch.IsToggled = html;
            if (!singledumplog)
            {
                HTMLDumpLogSwitch.IsEnabled = false;
                HTMLDumpLogLabel.IsEnabled = false;
                HTMLDumpLogLabel.TextColor = GHColors.Gray;
            }
            StreamingBankToMemorySwitch.IsToggled = streamingbanktomemory;
            StreamingBankToDiskSwitch.IsToggled = streamingbanktodisk;
            AllowBonesSwitch.IsToggled = allowbones;
            if (_gamePage != null) /* Cannot turn on or off in the middle of the game */
            {
                AllowBonesSwitch.IsEnabled = false;
                AllowBonesLabel.TextColor = GHColors.Gray;
            }
            AllowPetSwitch.IsToggled = allowpet;
            RecordSwitch.IsToggled = recordgame;
            if (_gamePage != null || (!RecordSwitch.IsToggled && GHApp.PlatformService.GetDeviceFreeDiskSpaceInBytes() < GHConstants.LowFreeDiskSpaceThresholdInBytes)) /* Cannot turn on or off in the middle of the game; need to save and restart; otherwise either relevant commands are not recorded or things may get prone to bugs */
            {
                RecordSwitch.IsEnabled = false;
                RecordLabel.TextColor = GHColors.Gray;
            }
            GZipSwitch.IsToggled = gzip;
            if (_gamePage != null) /* Cannot turn on or off in the middle of the game; need to save and restart */
            {
                GZipSwitch.IsEnabled = false;
                GZipLabel.TextColor = GHColors.Gray;
            }
            EmptyWishIsNothingSwitch.IsToggled = emptywishisnothing;
            CharacterClickActionSwitch.IsToggled = characterclickaction;
            MetricSystemSwitch.IsToggled = metricsystem;
            DiceAsRangesSwitch.IsToggled = diceasranges;
            DamageFormulaSwitch.IsToggled = damageformula;
            WornShowsEquipmentSwitch.IsToggled = wornshowsequipment;
            AutoDigSwitch.IsToggled = autodig;
            IgnoreStoppingSwitch.IsToggled = ignorestopping;
            SpellFavoritesAutoAddSwitch.IsToggled = GHApp.SpellFavoritesAutoAdd;
            SpellFavoritesInitialAddSwitch.IsToggled = GHApp.SpellFavoritesInitialAdd;
            DoubleClickSwitch.IsToggled = doubleclick;
            GetPositionArrowsSwitch.IsToggled = getpositionarrows;
            GetPositionLookArrowsSwitch.IsToggled = getpositionlookarrows;
            HoverInGetPositionSwitch.IsToggled = hoveringetposition;

            if (RightMousePicker.ItemsSource != null)
            {
                for (int i = 0; i < RightMousePicker.ItemsSource.Count; i++)
                {
                    object o = RightMousePicker.ItemsSource[i];
                    if (o is MouseCommandItem)
                    {
                        if (((MouseCommandItem)o).Value == rightmouse)
                        {
                            RightMousePicker.SelectedIndex = i;
                            break;
                        }
                    }
                }
            }

            if (MiddleMousePicker.ItemsSource != null)
            {
                for (int i = 0; i < MiddleMousePicker.ItemsSource.Count; i++)
                {
                    object o = MiddleMousePicker.ItemsSource[i];
                    if (o is MouseCommandItem)
                    {
                        if (((MouseCommandItem)o).Value == middlemouse)
                        {
                            MiddleMousePicker.SelectedIndex = i;
                            break;
                        }
                    }
                }
            }

            EngraveQuickEntry.Text = engravequick;
            UpdateEngraveQuickRecentButton();
            if (engraveqstyle >= 0 && engraveqstyle < EngraveQuickPicker.Items?.Count)
                EngraveQuickPicker.SelectedIndex = engraveqstyle;

            MouseSettingsLayout.IsVisible = GHApp.IsDesktop;

            PostGameStatusSwitch.IsToggled = postgamestatus;
#if !SENTRY
            PostDiagnosticDataSwitch.IsToggled = postdiagnostics;
#else
            PostDiagnosticDataGrid.IsVisible = false;
#endif
            PostXlogSwitch.IsToggled = postxlog;
            PostReplaysSwitch.IsToggled = postreplays;
            PostBonesSwitch.IsToggled = postbones;
            BonesListSwitch.IsToggled = boneslistisblack;
            _customGameStatusLink = customlink;
            CustomLinkLabel.Text = customlink == "" ? "Default" : "Custom";
            CustomLinkButton.Text = customlink == "" ? "Add" : "Edit";

            _customXlogAccountLink = customxlogaccountlink;
            CustomXlogAccountLinkLabel.Text = customxlogaccountlink == "" ? "Default" : "Custom";
            CustomXlogAccountButton.Text = customxlogaccountlink == "" ? "Link" : "Link";

            _customXlogPostLink = customxlogpostlink;
            CustomXlogPostLinkLabel.Text = customxlogpostlink == "" ? "Default" : "Custom";
            CustomXlogPostButton.Text = customxlogpostlink == "" ? "Link" : "Link";

            PostXlogUserNameEntry.Text = xlog_username;
            PostXlogPasswordEntry.Text = xlog_password;
            BonesAllowedUsersEntry.Text = bones_allowed_users;
            XlogReleaseAccountSwitch.IsToggled = xlog_release_account;
            XlogReleaseAccountGrid.IsVisible = GHApp.IsDebug;
            ForcePostBonesSwitch.IsToggled = forcepostbones;
            ForcePostBonesGrid.IsVisible = GHApp.IsDebug;
            if (GHApp.IsSaveFileTrackingNeeded)
            {
                SaveFileTrackingSwitch.IsToggled = save_file_tracking;
                if (_gamePage != null)
                {
                    SaveFileTrackingSwitch.IsEnabled = false;
                    SaveFileTrackingLabel.TextColor = GHColors.Gray;
                }
            }
            else
            {
                SaveFileTrackingGrid.IsVisible = false;
                SaveFileTrackingSwitch.IsToggled = false;
            }

            _customCloudStorageConnectionString = customcloudstorage;
            CustomCloudStorageLabel.Text = customcloudstorage == "" ? "Default" : "Custom";
            CustomCloudStorageButton.Text = customcloudstorage == "" ? "Add" : "Edit";
            UpdateAutoUploadReplaysEnabled();

            SimpleCommandBarButtonsLayout.IsVisible = simplecmdlayout;
            SimpleCommandBarButton1Picker.SelectedIndex = cmdidxs[0];
            SimpleCommandBarButton2Picker.SelectedIndex = cmdidxs[1];
            SimpleCommandBarButton3Picker.SelectedIndex = cmdidxs[2];
            SimpleCommandBarButton4Picker.SelectedIndex = cmdidxs[3];
            SimpleCommandBarButton5Picker.SelectedIndex = cmdidxs[4];
            SimpleCommandBarButton6Picker.SelectedIndex = cmdidxs[5];
            //SimpleCommandBarButton1Picker.IsEnabled = simplecmdlayout;
            //SimpleCommandBarButton2Picker.IsEnabled = simplecmdlayout;
            //SimpleCommandBarButton3Picker.IsEnabled = simplecmdlayout;
            //SimpleCommandBarButton4Picker.IsEnabled = simplecmdlayout;
            //SimpleCommandBarButton5Picker.IsEnabled = simplecmdlayout;
            //SimpleCommandBarButton6Picker.IsEnabled = simplecmdlayout;
            //SimpleCommandBarButton1Label.TextColor = simplecmdlayout ? (darkmode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            //SimpleCommandBarButton2Label.TextColor = simplecmdlayout ? (darkmode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            //SimpleCommandBarButton3Label.TextColor = simplecmdlayout ? (darkmode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            //SimpleCommandBarButton4Label.TextColor = simplecmdlayout ? (darkmode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            //SimpleCommandBarButton5Label.TextColor = simplecmdlayout ? (darkmode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            //SimpleCommandBarButton6Label.TextColor = simplecmdlayout ? (darkmode ? GHColors.White : GHColors.Black) : GHColors.Gray;

            FullCommandBarButtonsLayout.IsVisible = !simplecmdlayout;
            FullCommandBarButton1Picker.SelectedIndex = fullCmdIdxs[0];
            FullCommandBarButton2Picker.SelectedIndex = fullCmdIdxs[1];
            FullCommandBarButton3Picker.SelectedIndex = fullCmdIdxs[2];
            FullCommandBarButton4Picker.SelectedIndex = fullCmdIdxs[3];
            FullCommandBarButton5Picker.SelectedIndex = fullCmdIdxs[4];
            FullCommandBarButton6Picker.SelectedIndex = fullCmdIdxs[5];
            FullCommandBarButton7Picker.SelectedIndex = fullCmdIdxs[6];
            FullCommandBarButton8Picker.SelectedIndex = fullCmdIdxs[7];
            FullCommandBarButton9Picker.SelectedIndex = fullCmdIdxs[8];
            FullCommandBarButton10Picker.SelectedIndex = fullCmdIdxs[9];
            FullCommandBarButton11Picker.SelectedIndex = fullCmdIdxs[10];
            FullCommandBarButton12Picker.SelectedIndex = fullCmdIdxs[11];
            FullCommandBarButton13Picker.SelectedIndex = fullCmdIdxs[12];

            _primaryGPUCacheShownSize = SelectGPUCacheLevel(PrimaryGPUCachePicker, primarygpucache, false);
            _secondaryGPUCacheShownSize = SelectGPUCacheLevel(SecondaryGPUCachePicker, secondarygpucache, true);
            GeneralVolumeSlider.Value = (double)generalVolume;
            MusicVolumeSlider.Value = (double)musicVolume;
            AmbientVolumeSlider.Value = (double)ambientVolume;
            DialogueVolumeSlider.Value = (double)dialogueVolume;
            EffectsVolumeSlider.Value = (double)effectsVolume;
            UIVolumeSlider.Value = (double)UIVolume;
            for (int i = 0; i < MessageLengthPicker.Items.Count; i++)
            {
                int tryint = 0;
                if (int.TryParse(MessageLengthPicker.Items[i].ToString(), out tryint) && tryint > 0 && tryint == msgnum)
                {
                    MessageLengthPicker.SelectedIndex = i;
                    break;
                }
            }
            for (int i = 0; i < PetRowPicker.Items.Count; i++)
            {
                int tryint = 0;
                if (petrows == 99 && PetRowPicker.Items[i].ToString().Length >= 3 && PetRowPicker.Items[i].ToString().Substring(0, 3) == "Max")
                {
                    PetRowPicker.SelectedIndex = i;
                    break;
                }
                else if (int.TryParse(PetRowPicker.Items[i].ToString(), out tryint) && tryint > 0 && tryint == petrows)
                {
                    PetRowPicker.SelectedIndex = i;
                    break;
                }
            }
            ForceMaxMessageSwitch.IsToggled = forcemaxmsg;
            ShowExtendedStatusBarSwitch.IsToggled = showexstatus;
            LighterDarkeningSwitch.IsToggled = lighterdarkening;
            ColoredXRayVisionSwitch.IsToggled = xrayvision;
            AlternativeLayerDrawingSwitch.IsToggled = accuratedrawing;
#if !DEBUG
            if(!AlternativeLayerDrawingSwitch.IsToggled)
            {
                AlternativeLayerDrawingSwitch.IsEnabled = false;
                AlternativeDrawingLabel.TextColor = GHColors.Gray;
                AlternativeDrawingStackLayout.IsVisible = false;
            }
#endif
            WallEndSwitch.IsToggled = wallends;
            BreatheAnimationSwitch.IsToggled = breatheanimations;
            ItemTwinklesSwitch.IsToggled = itemtwinkles;
            //Put2BagSwitch.IsToggled = put2bag;
            //PrevWepSwitch.IsToggled = prevwep;
            LongerMessageHistorySwitch.IsToggled = longermsghistory;
            HideMessageHistorySwitch.IsToggled = hidemsghistory;
            DisableWindowsKeySwitch.IsToggled = disablewindowskey;
            DisableWindowsKeyGrid.IsVisible = GHApp.IsWindows || GHApp.IsWindowsAvalonia;
            AllowOptionKeysSwitch.IsToggled = allowoptionkeys;
            AllowOptionKeysGrid.IsVisible = GHApp.IsMacOS;
            DefaultVIKeysSwitch.IsToggled = defaultvikeys;
            UpdateKeyBindingsRowVisibility();
            ShowKeyboardShortcutsSwitch.IsToggled = showkeyboardshortcuts;
            UseSingleMoreCommandsPageSwitch.IsToggled = singlecmdpage;
            ShowSkillContextButtonSwitch.IsToggled = skillbutton;
            ShowPolearmContextButtonSwitch.IsToggled = polearmbutton;
            EquipmentFlipAnimationSwitch.IsToggled = equipmentflipanimation;
            ShowEquipmentIconsSwitch.IsToggled = showequipmenticons;
            SetGamepadInitialValues();
            _doChangeVolume = true; // !GHApp.IsMuted;
        }

        /* In the order of GHApp.GamepadGrips */
        private Picker[] GamepadGripPickers
        {
            get { return new Picker[] { GamepadGripL4Picker, GamepadGripL5Picker, GamepadGripR4Picker, GamepadGripR5Picker }; }
        }

        /* In the order of GHApp.GamepadTriggers (L2, R2); each has GHApp.GamepadTriggerSlotCount slot pickers */
        private Picker[][] GamepadTriggerSlotPickers
        {
            get
            {
                return new Picker[][]
                {
                    new Picker[] { GamepadTriggerLTSlot1Picker, GamepadTriggerLTSlot2Picker, GamepadTriggerLTSlot3Picker, GamepadTriggerLTSlot4Picker,
                        GamepadTriggerLTSlot5Picker, GamepadTriggerLTSlot6Picker, GamepadTriggerLTSlot7Picker, GamepadTriggerLTSlot8Picker },
                    new Picker[] { GamepadTriggerRTSlot1Picker, GamepadTriggerRTSlot2Picker, GamepadTriggerRTSlot3Picker, GamepadTriggerRTSlot4Picker,
                        GamepadTriggerRTSlot5Picker, GamepadTriggerRTSlot6Picker, GamepadTriggerRTSlot7Picker, GamepadTriggerRTSlot8Picker },
                };
            }
        }

        /* In the order of GHApp.GamepadTriggers */
        private Picker[] GamepadTriggerPickers
        {
            get { return new Picker[] { GamepadTriggerLTPicker, GamepadTriggerRTPicker }; }
        }

        /* In the order of GHApp.GamepadTriggers: R1 + L2, L1 + R2 */
        private Picker[] GamepadTriggerSecondaryPickers
        {
            get { return new Picker[] { GamepadTriggerLTSecondaryPicker, GamepadTriggerRTSecondaryPicker }; }
        }

        /* The Controller section is shown whenever a controller can be used, whatever the Use Controller setting, so
           that the setting can always be turned back on; the grip pickers only when grips exist */
        private void SetGamepadInitialValues()
        {
            bool available = GHApp.IsGamepadAvailable;
            GamepadSettingsLayout.IsVisible = available;
            GamepadGripLayout.IsVisible = available && GHGamepadService.Capabilities.HasGrips;
            GamepadEnabledSwitch.IsToggled = GHApp.GamepadEnabled;
            GamepadHideCommandBarSwitch.IsToggled = GHApp.GamepadHideCommandBar;
            GamepadHideStoneButtonsSwitch.IsToggled = GHApp.GamepadHideStoneButtons;
            GamepadMoveLeftButtonsSwitch.IsToggled = GHApp.GamepadMoveLeftButtons;
            UpdateGamepadMoveLeftButtonsRow();
            GamepadAimAndConfirmSwitch.IsToggled = GHApp.GamepadAimAndConfirm;
            GamepadTurnGridSwitch.IsToggled = GHApp.GamepadTurnGrid;
            UpdateCommandSectionVisibility();

            int i;
            float hintScale = GHApp.GamepadHintScale;
            int hintSizeIndex = 0;
            for (i = 0; i < GHApp.GamepadHintScaleItems.Count; i++)
            {
                if (Math.Abs(GHApp.GamepadHintScaleItems[i].Value - hintScale) < 0.001f)
                {
                    hintSizeIndex = i;
                    break;
                }
            }
            GamepadHintSizePicker.SelectedIndex = hintSizeIndex;
            GamepadControlStylePicker.SelectedIndex = (int)GHApp.GamepadControlStyle;
            UpdateGamepadControlStyleRows();

            Picker[] pickers = GamepadGripPickers;
            for (i = 0; i < pickers.Length && i < GHApp.GamepadGrips.Length; i++)
            {
                GHGamepadButton grip = GHApp.GamepadGrips[i];
                pickers[i].SelectedIndex = GHApp.GamepadGripCommandIndexInList(GHApp.GetGamepadGripCommand(grip), GHApp.DefaultGamepadGripCommand(grip));
            }

            Picker[][] slotPickers = GamepadTriggerSlotPickers;
            Picker[] triggerPickers = GamepadTriggerPickers;
            Picker[] secondaryPickers = GamepadTriggerSecondaryPickers;
            int t, slot;
            for (t = 0; t < slotPickers.Length && t < GHApp.GamepadTriggers.Length; t++)
            {
                GHGamepadButton trigger = GHApp.GamepadTriggers[t];
                for (slot = 0; slot < slotPickers[t].Length && slot < GHApp.GamepadTriggerSlotCount; slot++)
                {
                    slotPickers[t][slot].SelectedIndex = GHApp.GamepadGripCommandIndexInList(
                        GHApp.GetGamepadTriggerSlotCommand(trigger, slot), GHApp.DefaultGamepadTriggerSlotCommand(trigger, slot));
                }
                triggerPickers[t].SelectedIndex = GHApp.GamepadTriggerCommandIndexInList(
                    GHApp.GetGamepadTriggerCommand(trigger), GHApp.DefaultGamepadTriggerCommand(trigger));
                secondaryPickers[t].SelectedIndex = GHApp.GamepadTriggerCommandIndexInList(
                    GHApp.GetGamepadTriggerSecondaryCommand(trigger), GHApp.DefaultGamepadTriggerSecondaryCommand(trigger));
            }
        }

        /* Quick Radials while the Controller section is shown and Use Controller is on; Bar Commands otherwise, and
           also while Hide Command Bar is off */
        private void UpdateCommandSectionVisibility()
        {
            bool triggers = GamepadSettingsLayout.IsVisible && GamepadEnabledSwitch.IsToggled;
            GamepadTriggerLayout.IsVisible = triggers;
            BarCommandsLayout.IsVisible = !triggers || !GamepadHideCommandBarSwitch.IsToggled;
        }

        private void GamepadEnabledSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            UpdateCommandSectionVisibility();
        }

        private void GamepadHideCommandBarSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            UpdateCommandSectionVisibility();
        }

        private void GamepadHideStoneButtonsSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            UpdateGamepadMoveLeftButtonsRow();
        }

        /* Move Left Buttons needs the stone buttons' area; while they are not hidden, it is disabled and keeps its value */
        private void UpdateGamepadMoveLeftButtonsRow()
        {
            bool enabled = GamepadHideStoneButtonsSwitch.IsToggled;
            GamepadMoveLeftButtonsSwitch.IsEnabled = enabled;
            GamepadMoveLeftButtonsLabel.TextColor = enabled ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
        }

        private void GamepadControlStylePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateGamepadControlStyleRows();
        }

        /* Grid While Turning belongs to the Facing control style and Aim and Confirm to the Standard one; a hidden row
           keeps its value */
        private void UpdateGamepadControlStyleRows()
        {
            bool facing = GamepadControlStylePicker.SelectedIndex == (int)GHGamepadControlStyle.Facing;
            GamepadTurnGridGrid.IsVisible = facing;
            GamepadAimAndConfirmGrid.IsVisible = !facing;
        }

        /* Applied at once: the switch through GHApp.GamepadEnabled, which also sets GHGamepadService */
        private void SaveGamepadSettings()
        {
            GHApp.GamepadEnabled = GamepadEnabledSwitch.IsToggled;
            Preferences.Set("GamepadEnabled", GamepadEnabledSwitch.IsToggled);
            GHApp.GamepadHideCommandBar = GamepadHideCommandBarSwitch.IsToggled;
            Preferences.Set("GamepadHideCommandBar", GamepadHideCommandBarSwitch.IsToggled);
            GHApp.GamepadHideStoneButtons = GamepadHideStoneButtonsSwitch.IsToggled;
            Preferences.Set("GamepadHideStoneButtons", GamepadHideStoneButtonsSwitch.IsToggled);
            GHApp.GamepadMoveLeftButtons = GamepadMoveLeftButtonsSwitch.IsToggled;
            Preferences.Set("GamepadMoveLeftButtons", GamepadMoveLeftButtonsSwitch.IsToggled);
            ScreenScaleItem hintSizeItem = GamepadHintSizePicker.SelectedItem as ScreenScaleItem;
            if (hintSizeItem != null)
            {
                GHApp.GamepadHintScale = hintSizeItem.Value;
                Preferences.Set("GamepadHintScale", hintSizeItem.Value);
            }
            GHGamepadControlStyle controlStyle = GamepadControlStylePicker.SelectedIndex == (int)GHGamepadControlStyle.Facing
                ? GHGamepadControlStyle.Facing : GHGamepadControlStyle.Standard;
            GHApp.GamepadControlStyle = controlStyle;
            Preferences.Set("GamepadControlStyle", (int)controlStyle);
            GHApp.GamepadAimAndConfirm = GamepadAimAndConfirmSwitch.IsToggled;
            Preferences.Set("GamepadAimAndConfirm", GamepadAimAndConfirmSwitch.IsToggled);
            GHApp.GamepadTurnGrid = GamepadTurnGridSwitch.IsToggled;
            Preferences.Set("GamepadTurnGrid", GamepadTurnGridSwitch.IsToggled);

            Picker[] pickers = GamepadGripPickers;
            int i;
            for (i = 0; i < pickers.Length && i < GHApp.GamepadGrips.Length; i++)
            {
                int index = pickers[i].SelectedIndex;
                if (index < 0 || index >= GHApp.GamepadGripCommandItems.Count)
                    continue;
                GHGamepadButton grip = GHApp.GamepadGrips[i];
                int command = GHApp.GamepadGripCommandItems[index].GHCommand;
                GHApp.SetGamepadGripCommand(grip, command);
                Preferences.Set(GHApp.GamepadGripPreferenceKey(grip), command);
            }

            Picker[][] slotPickers = GamepadTriggerSlotPickers;
            Picker[] triggerPickers = GamepadTriggerPickers;
            Picker[] secondaryPickers = GamepadTriggerSecondaryPickers;
            int t, slot;
            for (t = 0; t < slotPickers.Length && t < GHApp.GamepadTriggers.Length; t++)
            {
                GHGamepadButton trigger = GHApp.GamepadTriggers[t];
                int secondaryIndex = secondaryPickers[t].SelectedIndex;
                if (secondaryIndex >= 0 && secondaryIndex < GHApp.GamepadTriggerCommandItems.Count)
                {
                    int secondaryCommand = GHApp.GamepadTriggerCommandItems[secondaryIndex].GHCommand;
                    GHApp.SetGamepadTriggerSecondaryCommand(trigger, secondaryCommand);
                    Preferences.Set(GHApp.GamepadTriggerSecondaryPreferenceKey(trigger), secondaryCommand);
                }
                for (slot = 0; slot < slotPickers[t].Length && slot < GHApp.GamepadTriggerSlotCount; slot++)
                {
                    int index = slotPickers[t][slot].SelectedIndex;
                    if (index < 0 || index >= GHApp.GamepadGripCommandItems.Count)
                        continue;
                    int command = GHApp.GamepadGripCommandItems[index].GHCommand;
                    GHApp.SetGamepadTriggerSlotCommand(trigger, slot, command);
                    Preferences.Set(GHApp.GamepadTriggerSlotPreferenceKey(trigger, slot), command);
                }

                int triggerIndex = triggerPickers[t].SelectedIndex;
                if (triggerIndex >= 0 && triggerIndex < GHApp.GamepadTriggerCommandItems.Count)
                {
                    int triggerCommand = GHApp.GamepadTriggerCommandItems[triggerIndex].GHCommand;
                    GHApp.SetGamepadTriggerCommand(trigger, triggerCommand);
                    Preferences.Set(GHApp.GamepadTriggerPreferenceKey(trigger), triggerCommand);
                }
            }
        }

#if GNH_AVALONIA && LINUX
        private bool _settingApplicationMenuEntrySwitch = false;
#endif

        /* Adds or removes the AppImage's menu entry at once; on failure the switch returns to its previous state */
        private async void ApplicationMenuEntrySwitch_Toggled(object sender, ToggledEventArgs e)
        {
            try
            {
                await ApplicationMenuEntrySwitch_ToggledAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task ApplicationMenuEntrySwitch_ToggledAsync(object sender, ToggledEventArgs e)
        {
#if GNH_AVALONIA && LINUX
            if (_settingApplicationMenuEntrySwitch)
                return;
            bool succeeded = e.Value ? GnollHackM.GHAvaloniaDesktopEntry.Install() : GnollHackM.GHAvaloniaDesktopEntry.Remove();
            if (!succeeded)
            {
                _settingApplicationMenuEntrySwitch = true;
                ApplicationMenuEntrySwitch.IsToggled = !e.Value;
                _settingApplicationMenuEntrySwitch = false;
                await ShowMessagePopupAsync("Application Menu",
                    "GnollHack could not " + (e.Value ? "add" : "remove") + " the application menu entry. The game log has the details.", "OK");
            }
#else
            await Task.CompletedTask;
#endif
        }

        private void ClassicStatusBarSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (ClassicStatusBarSwitch.IsToggled)
            {
                OrbSwitch.IsEnabled = true;
                OrbsLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                PetSwitch.IsEnabled = false;
                PetsLabel.TextColor = GHColors.Gray;
                DesktopStatusBarSwitch.IsEnabled = false;
                DesktopStatusBarLabel.TextColor = GHColors.Gray;
                ShowScoreSwitch.IsEnabled = false;
                ShowScoreLabel.TextColor = GHColors.Gray;
                ShowXPSwitch.IsEnabled = false;
                ShowXPLabel.TextColor = GHColors.Gray;
                RightAligned2ndRowSwitch.IsEnabled = false;
                RightAligned2ndRowLabel.TextColor = GHColors.Gray;
            }
            else
            {
                OrbSwitch.IsEnabled = false;
                OrbsLabel.TextColor = GHColors.Gray;
                PetSwitch.IsEnabled = true;
                PetsLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                DesktopStatusBarSwitch.IsEnabled = true;
                DesktopStatusBarLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                ShowScoreSwitch.IsEnabled = true;
                ShowScoreLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                ShowXPSwitch.IsEnabled = true;
                ShowXPLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                RightAligned2ndRowSwitch.IsEnabled = true;
                RightAligned2ndRowLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            }
            OrbSwitch_Toggled(sender, new ToggledEventArgs(OrbSwitch.IsToggled));
            PetSwitch_Toggled(sender, new ToggledEventArgs(PetSwitch.IsToggled));
        }

        private void OrbSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (!ClassicStatusBarSwitch.IsToggled || OrbSwitch.IsToggled)
            {
                MaxHealthInOrbSwitch.IsEnabled = true;
                MaxHealthInOrbLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                MaxManaInOrbSwitch.IsEnabled = true;
                MaxManaInOrbLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            }
            else
            {
                MaxHealthInOrbSwitch.IsEnabled = false;
                MaxHealthInOrbLabel.TextColor = GHColors.Gray;
                MaxManaInOrbSwitch.IsEnabled = false;
                MaxManaInOrbLabel.TextColor = GHColors.Gray;
            }
        }

        private void PetSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (!ClassicStatusBarSwitch.IsToggled && PetSwitch.IsToggled)
            {
                PetRowPicker.IsEnabled = true;
                PetRowsLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            }
            else
            {
                PetRowPicker.IsEnabled = false;
                PetRowsLabel.TextColor = GHColors.Gray;
            }
        }

        private void SilentModeSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            GHApp.SilentMode = SilentModeSwitch.IsToggled;
            //_doChangeVolume = !GHApp.IsMuted;
        }

        private void StreamingBankToMemorySwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (e.Value && StreamingBankToDiskSwitch.IsToggled)
                StreamingBankToDiskSwitch.IsToggled = false;
        }

        private void StreamingBankToDiskSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (e.Value && StreamingBankToMemorySwitch.IsToggled)
                StreamingBankToMemorySwitch.IsToggled = false;
        }

        private void OverseerClientToolsSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (!OverseerGameActionsGrid.IsVisible || !OverseerGameActionsSwitch.IsEnabled)
                return;

            /* Enforce dependency: Game Actions requires Client Data Access */
            if (!e.Value)
            {
                GHApp.OverseerEnableGameActions = false;
                Preferences.Set(GHConstants.OverseerEnableGameActionsKey, false);
                OverseerGameActionsSwitch.IsToggled = false;
            }
            
            /* Game Actions is not active yet, keep it disabled */
            OverseerGameActionsSwitch.IsEnabled = false;
            OverseerGameActionsLabel.TextColor = GHColors.Gray;
        }

        private void OverseerConsentResetButton_Clicked(object sender, EventArgs e)
        {
            GHApp.OverseerTermsAcceptedVersion = "";
            Preferences.Remove(GHConstants.OverseerTermsAcceptedVersionKey);
            UpdateConsentLabel("");
        }

        private void UpdateConsentLabel(string acceptedVersion)
        {
            if (!string.IsNullOrEmpty(acceptedVersion))
            {
                OverseerConsentStatusLabel.Text = "Accepted";
                OverseerConsentResetButton.IsEnabled = true;
                OverseerConsentResetButton.TextColor = GHColors.White;
            }
            else
            {
                OverseerConsentStatusLabel.Text = "None";
                OverseerConsentResetButton.IsEnabled = false;
                OverseerConsentResetButton.TextColor = GHColors.Gray;
            }
        }

        private void UpdateLocalAddressEntryEnabled(bool enabled)
        {
            OverseerLocalAddressEntry.IsEnabled = enabled;
            OverseerLocalAddressEntryLabel.TextColor = enabled
                ? (GHApp.DarkMode ? GHColors.White : GHColors.Black)
                : GHColors.Gray;
            OverseerLocalAddressEntry.TextColor = enabled
                ? (GHApp.DarkMode ? GHColors.White : GHColors.Black)
                : GHColors.Gray;
            OverseerLocalUserNameEntry.IsEnabled = enabled;
            OverseerLocalUserNameLabel.TextColor = enabled
                ? (GHApp.DarkMode ? GHColors.White : GHColors.Black)
                : GHColors.Gray;
            OverseerLocalUserNameEntry.TextColor = enabled
                ? (GHApp.DarkMode ? GHColors.White : GHColors.Black)
                : GHColors.Gray;
            OverseerLocalPasswordEntry.IsEnabled = enabled;
            OverseerLocalPasswordLabel.TextColor = enabled
                ? (GHApp.DarkMode ? GHColors.White : GHColors.Black)
                : GHColors.Gray;
            OverseerLocalPasswordEntry.TextColor = enabled
                ? (GHApp.DarkMode ? GHColors.White : GHColors.Black)
                : GHColors.Gray;
        }

        private void OverseerLocalAddressSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            UpdateLocalAddressEntryEnabled(e.Value);
        }

        private void DeveloperSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (e.Value)
            {
                LogMessageSwitch.IsEnabled = true;
                LogMessageLabel.IsEnabled = true;
                LogMessageLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                LowLevelLogSwitch.IsEnabled = true;
                LowLevelLogLabel.IsEnabled = true;
                LowLevelLogLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                ScreenLogSwitch.IsEnabled = true;
                ScreenLogLabel.IsEnabled = true;
                ScreenLogLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                FrameProfilerSwitch.IsEnabled = true;
                FrameProfilerLabel.IsEnabled = true;
                FrameProfilerLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                FrameMarkerSwitch.IsEnabled = true;
                FrameMarkerLabel.IsEnabled = true;
                FrameMarkerLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                DebugPostChannelSwitch.IsEnabled = true;
                DebugPostChannelLabel.IsEnabled = true;
                DebugPostChannelLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            }
            else
            {
                LogMessageSwitch.IsEnabled = false;
                LogMessageSwitch.IsToggled = false;
                LogMessageLabel.IsEnabled = false;
                LogMessageLabel.TextColor = GHColors.Gray;
                LowLevelLogSwitch.IsEnabled = false;
                LowLevelLogSwitch.IsToggled = false;
                LowLevelLogLabel.IsEnabled = false;
                LowLevelLogLabel.TextColor = GHColors.Gray;
                ScreenLogSwitch.IsEnabled = false;
                ScreenLogSwitch.IsToggled = false;
                ScreenLogLabel.IsEnabled = false;
                ScreenLogLabel.TextColor = GHColors.Gray;
                FrameProfilerSwitch.IsEnabled = false;
                FrameProfilerSwitch.IsToggled = false;
                FrameProfilerLabel.IsEnabled = false;
                FrameProfilerLabel.TextColor = GHColors.Gray;
                FrameMarkerSwitch.IsEnabled = false;
                FrameMarkerSwitch.IsToggled = false;
                FrameMarkerLabel.IsEnabled = false;
                FrameMarkerLabel.TextColor = GHColors.Gray;
                DebugPostChannelSwitch.IsEnabled = false;
                DebugPostChannelSwitch.IsToggled = false;
                DebugPostChannelLabel.IsEnabled = false;
                DebugPostChannelLabel.TextColor = GHColors.Gray;
            }
        }

        private void SingleDumpLogSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (e.Value)
            {
                HTMLDumpLogSwitch.IsEnabled = true;
                HTMLDumpLogLabel.IsEnabled = true;
                HTMLDumpLogLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            }
            else
            {
                HTMLDumpLogSwitch.IsEnabled = false;
                HTMLDumpLogLabel.IsEnabled = false;
                HTMLDumpLogLabel.TextColor = GHColors.Gray;
            }
        }

        private async Task MaybeShowPleaseWait()
        {
            bool _unloadBanks;
            bool _loadBanks;
            bool _setupFiles;

            GetBankLoadingVariables(out _unloadBanks, out _setupFiles, out _loadBanks);

            if (_unloadBanks || _setupFiles || _loadBanks)
            {
                WaitLayout.IsVisible = true;
                ForceLayout();
                await Task.Delay(100);
            }
        }

        private void GetBankLoadingVariables(out bool unloadBanks, out bool setupFiles, out bool loadBanks)
        {
            unloadBanks = false;
            setupFiles = false;
            loadBanks = false;

            if (SoundBankSwitch.IsToggled != GHApp.LoadBanks)
            {
                if (GHApp.LoadBanks)
                    loadBanks = true;
                else
                    loadBanks = false;
            }

            bool readmem_oldvalue = Preferences.Get("ReadStreamingBankToMemory", GHApp.DefaultStreamingBankToMemory);
            bool copydisk_oldvalue = Preferences.Get("CopyStreamingBankToDisk", GHConstants.DefaultCopyStreamingBankToDisk);

            if (StreamingBankToMemorySwitch.IsToggled != readmem_oldvalue || StreamingBankToDiskSwitch.IsToggled != copydisk_oldvalue)
            {
                unloadBanks = true;
                setupFiles = true;
                loadBanks = true;
            }
        }

        private async void CloseButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await ClosePageAsync(true);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                CloseButton.IsEnabled = true;
                PopupGrid.IsVisible = false;
                WaitLayout.IsVisible = false;
            }
        }

        private async Task ClosePageAsync(bool playClickedSound)
        {
            CloseButton.IsEnabled = false;
            _backPressed = true;
            _closeCheckFailedView = null;
            if (playClickedSound)
                AppUtils.PlayButtonClickedSound();
            SetTournamentModeLabelColors(TournamentSwitch.IsToggled);
            //PostXlogUserNameLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            BonesAllowedUsersLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            EngraveQuickLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
#if DEBUG
            if (OverseerLocalAddressEntryGrid.IsVisible)
                OverseerLocalAddressEntryLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
#endif
            if (EngraveQuickEntry.Text != null && EngraveQuickEntry.Text != "")
            {
                if (!EngraveQuickTextValidationExpression.IsMatch(EngraveQuickEntry.Text))
                {
                    EngraveQuickLabel.TextColor = GHColors.Red;
                    _closeCheckFailedView = EngraveQuickEntry;
                    await MainScrollView.ScrollToAsync(EngraveQuickGrid.X, EngraveQuickGrid.Y, true);
                    EngraveQuickEntry.Focus();
                    CloseButton.IsEnabled = true;
                    _backPressed = false;
                    return;
                }
            }
            if (PostXlogUserNameEntry.Text != null && PostXlogUserNameEntry.Text != "")
            {
                if (!XlogUserNameValidationExpression.IsMatch(PostXlogUserNameEntry.Text))
                {
                    PostXlogUserNameLabel.TextColor = GHColors.Red;
                    _closeCheckFailedView = PostXlogUserNameEntry;
                    await MainScrollView.ScrollToAsync(PostXlogUserNameGrid.X, PostXlogUserNameGrid.Y, true);
                    PostXlogUserNameEntry.Focus();
                    CloseButton.IsEnabled = true;
                    _backPressed = false;
                    return;
                }
            }
            if (BonesAllowedUsersEntry.Text != null && BonesAllowedUsersEntry.Text != "")
            {
                if (!BonesAllowedUsersValidationExpression.IsMatch(BonesAllowedUsersEntry.Text))
                {
                    BonesAllowedUsersLabel.TextColor = GHColors.Red;
                    _closeCheckFailedView = BonesAllowedUsersEntry;
                    await MainScrollView.ScrollToAsync(BonesAllowedUsersGrid.X, BonesAllowedUsersGrid.Y, true);
                    BonesAllowedUsersEntry.Focus();
                    CloseButton.IsEnabled = true;
                    _backPressed = false;
                    return;
                }
            }

#if DEBUG
            if (OverseerLocalAddressSwitch.IsToggled && !string.IsNullOrWhiteSpace(OverseerLocalAddressEntry.Text))
            {
                if (!Uri.TryCreate(OverseerLocalAddressEntry.Text, UriKind.Absolute, out Uri uriResult) || (uriResult.Scheme != Uri.UriSchemeHttp && uriResult.Scheme != Uri.UriSchemeHttps))
                {
                    OverseerLocalAddressEntryLabel.TextColor = GHColors.Red;
                    _closeCheckFailedView = OverseerLocalAddressEntry;
                    await MainScrollView.ScrollToAsync(OverseerLocalAddressEntryGrid.X, OverseerLocalAddressEntryGrid.Y, true);
                    OverseerLocalAddressEntry.Focus();
                    CloseButton.IsEnabled = true;
                    _backPressed = false;
                    return;
                }
            }
#endif

            if (TournamentSwitch.IsToggled)
            {
                if (!GHApp.XlogUserNameVerified || !GHApp.AreCredentialsVerified(PostXlogUserNameEntry.Text, PostXlogPasswordEntry.Text))
                {
                    if (!GHApp.HasInternetAccess)
                    {
                        PopupTitleLabel.TextColor = GHColors.Orange;
                        PopupTitleLabel.Text = "No Internet Connection";
                        PopupLabel.Text = "Tournament Mode requires an internet connection to verify the user name and password in the Server Posting section.";
                        PopupOkButton.IsEnabled = true;
                        PopupGrid.IsVisible = true;
                        CloseButton.IsEnabled = true;
                        _backPressed = false;
                        _closeCheckFailedView = PostXlogUserNameEntry;
                        await MainScrollView.ScrollToAsync(0, PostXlogUserNameGrid.Y, true);
                        return;
                    }
                    GHApp.SetXlogUserNameVerified(false, null, null);
                    bool hasNoUserName = string.IsNullOrEmpty(PostXlogUserNameEntry.Text);
                    bool hasNoPassword = string.IsNullOrEmpty(PostXlogPasswordEntry.Text);
                    if (!hasNoUserName && !hasNoPassword)
                    {
                        PopupTitleLabel.TextColor = GHColors.TitleGoldColor;
                        PopupTitleLabel.Text = "Credentials Verification";
                        PopupLabel.Text = "Verifying credentials... Please wait.";
                        PopupOkButton.IsEnabled = true;
                        PopupGrid.IsVisible = true;
                        GHApp.XlogUserName = PostXlogUserNameEntry.Text;
                        GHApp.XlogPassword = PostXlogPasswordEntry.Text;
                        GHApp.XlogReleaseAccount = XlogReleaseAccountSwitch.IsToggled;
                        GHApp.XlogCredentialsIncorrect = false;
                        await GHApp.SendXLogEntry("", 1, 0, new List<GHPostAttachment>(), true);
                        PopupGrid.IsVisible = false;
                    }
                    if (!GHApp.XlogUserNameVerified)
                    {
                        PopupTitleLabel.TextColor = GHColors.Orange;
                        PopupTitleLabel.Text = "Tournament Verification";
                        PopupLabel.Text = "User name and password in the Server Posting section must be verified for the Tournament Mode.";
                        PopupOkButton.IsEnabled = true;
                        PopupGrid.IsVisible = true;
                        CloseButton.IsEnabled = true;
                        _backPressed = false;
                        _closeCheckFailedView = PostXlogUserNameEntry;
                        await MainScrollView.ScrollToAsync(0, PostXlogUserNameGrid.Y, true);
                        return;
                    }
                }
            }
            await MaybeShowPleaseWait();
            await SetSettingValues();
            _mainPage?.StartCarouselViewAndEnableButtons();
            await GHApp.PopModalPageAsync();
            GHApp.UpdateFreeDiskSpace();
            GHApp.UpdateUsedMemory();
            GHApp.PublishGPUDiagnosticTags();
        }

        public bool HandleSpecialKeyPress(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift)
        {
            if (GHApp.PushingModalPage || GHApp.IsSystemBrowserOpen) /* Ignore key presses when opening a page or using a system browser */
                return true;

            bool handled = false;
            if (WaitLayout.IsVisible)
                return true;
            if (TryHandleGamepadPickerKey(key))
                return true;

            try
            {
                /* handled is read as soon as this method returns, so the key is claimed
                   here; the dispatched lambda yields at its first await */
                if (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter)
                {
                    handled = true;
                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        try
                        {
                            if (PopupGrid.IsVisible)
                            {
                                if (PopupOkButton.IsEnabled && PopupOkButton.IsVisible)
                                {
                                    PopupOkButton_Clicked(PopupOkButton, EventArgs.Empty);
                                }
                            }
                            else if (TextGrid.IsVisible)
                            {
                                if (TextCancelButton.IsEnabled && key == GHSpecialKey.Escape)
                                {
                                    TextCancelButton_Clicked(TextCancelButton, EventArgs.Empty);
                                }
                                else if (TextOkButton.IsEnabled && key == GHSpecialKey.Enter)
                                {
                                    TextOkButton_Clicked(TextOkButton, EventArgs.Empty);
                                }
                            }
                            else if (!_gamepadNavigator.Main.EndFocusedTextEdit()) /* A focused text field only ends its edit */
                            {
                                if (CloseButton.IsEnabled)
                                    await ClosePageAsync(true);
                            }
                        }
                        catch (Exception ex)
                        {
                            GHApp.ReportCaughtException(ex);
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            return handled;
        }


        private CustomImageButton _linkButtonClicked = null;
        private Label _linkLabel = null;
        private int _linkIndex = 0;

        private string _customGameStatusLink = "";
        private void CustomLinkButton_Clicked(object sender, EventArgs e)
        {
            CustomLinkButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            _linkButtonClicked = CustomLinkButton;
            _linkLabel = CustomLinkLabel;
            _linkIndex = 0;
            TextCaption.Text = "Enter Custom Webhook Link:";
            TextEntry.Placeholder = "Enter the link here";
            TextEntry.Text = _customGameStatusLink;
            TextEntry.IsEnabled = true;
            TextOkButton.IsEnabled = true;
            TextCancelButton.IsEnabled = true;
            TextGrid.IsVisible = true;
        }

        private void TextOkButton_Clicked(object sender, EventArgs e)
        {
            TextOkButton.IsEnabled = false;
            TextCancelButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            string res = TextEntry.Text;
            if (string.IsNullOrWhiteSpace(TextEntry.Text))
            {
                res = "";
            }
            else
            {
                res.Trim();
            }

            bool isValid;
            switch (_linkIndex)
            {
                default:
                case 0:
                case 1:
                case 2:
                    isValid = AppUtils.IsValidHttpsURL(res);
                    break;
                case 3:
                    isValid = true; /* any custom connection string does currently */
                    break;
            }

            if (res != "" && !isValid)
            {
#if GNH_MAUI
                TextFrame.Stroke = SolidColorBrush.Red;
#else
                TextFrame.BorderColor = GHColors.Red;
#endif
                TextEntry.Focus();
                TextOkButton.IsEnabled = true;
                TextCancelButton.IsEnabled = true;
                return;
            }

            bool isLinkEmpty;
            switch(_linkIndex)
            {
                default:
                case 0:
                    _customGameStatusLink = res;
                    isLinkEmpty = _customGameStatusLink == "";
                    break;
                case 1:
                    _customXlogAccountLink = res;
                    isLinkEmpty = _customXlogAccountLink == "";
                    break;
                case 2:
                    _customXlogPostLink = res;
                    isLinkEmpty = _customXlogPostLink == "";
                    break;
                case 3:
                    _customCloudStorageConnectionString = res;
                    isLinkEmpty = _customCloudStorageConnectionString == "";
                    break;
            }

            if (_linkButtonClicked == null) _linkButtonClicked = CustomLinkButton;
            if (_linkLabel == null) _linkLabel = CustomLinkLabel;

            if (res == "")
                _linkLabel.Text = "Default";
            else
                _linkLabel.Text = "Custom";

            if(_linkIndex != 1)
                _linkButtonClicked.Text = isLinkEmpty ? "Add" : "Edit";
            UpdateAutoUploadReplaysEnabled();

            TextGrid.IsVisible = false;
            TextEntry.Text = "";
            TextEntry.Unfocus();
            TextEntry.IsEnabled = false;
            TextCaption.Text = "";
#if GNH_MAUI
            TextFrame.Stroke = SolidColorBrush.Black;
#else
            TextFrame.BorderColor = GHColors.Black;
#endif

            _linkButtonClicked.IsEnabled = true;
        }


        private void TextCancelButton_Clicked(object sender, EventArgs e)
        {
            TextOkButton.IsEnabled = false;
            TextCancelButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            TextGrid.IsVisible = false;
            TextEntry.Text = "";
            TextEntry.Unfocus();
            TextEntry.IsEnabled = false;
            TextCaption.Text = "";
#if GNH_MAUI
            TextFrame.Stroke = SolidColorBrush.Black;
#else
            TextFrame.BorderColor = GHColors.Black;
#endif

            if (_linkButtonClicked == null) _linkButtonClicked = CustomLinkButton;
            _linkButtonClicked.IsEnabled = true;
        }

        private bool _backPressed = false;

        /* True while the Key Bindings screen opened from here is on top; its Default Vi-Keys changes are read back on return */
        private bool _keyBindingsPageOpen = false;

        /* Desktop, or Android and iOS while a hardware keyboard is connected; only with the engine's key binding exports */
        private void UpdateKeyBindingsRowVisibility()
        {
            KeyBindingsGrid.IsVisible = GHApp.KeyBindingsEngineSupport && (GHApp.IsDesktop || GHApp.IsKeyboardConnected);
        }

        /* Null until the binding files are read, and when they cannot be */
        private GHKeyBindingPresetStatus _keyBindingsPreset = null;
        private int _keyBindingsPresetSerial = 0;

        /* Reads the preset in use on a worker thread, as reading the binding files can wait and retry */
        private async void RefreshKeyBindingsPreset()
        {
            try
            {
                int serial = ++_keyBindingsPresetSerial;
                if (!KeyBindingsGrid.IsVisible)
                    return;
                string storedId = Preferences.Get(KeyBindingsPage.ActiveTemplatePreferenceKey, "");
                GHKeyBindingTemplate template;
                GHKeyBindingTemplateOptions options;
                GHKeyboardLayout layout = GHKeyBindingTemplates.TryParseActiveId(storedId, out template, out options)
                    && template.Kind == GHKeyBindingTemplateKind.Wasd ? KeyBindingsPage.ReadChosenLayout() : null;
                GHKeyBindingPlatform platform = KeyBindingsPage.CurrentPlatform();
                bool gripBridgeActive = GHGamepadKeyMap.BridgeActive;
                GHKeyBindingPresetStatus status = await Task.Run(() =>
                {
                    GHKeyBindingCatalog catalog = GHApp.KeyBindingCatalog;
                    if (catalog == null)
                        return null;
                    GHKeyBindingFilesReadResult files = GHKeyBindingFile.ReadAll(GHApp.OptionsFilePath, GHApp.KeyBindingsFilePath,
                        GHApp.KeymapFilePath, GHApp.MacrosFilePath, catalog);
                    return GHKeyBindingPresetStatus.Create(files, catalog, storedId, layout, platform, gripBridgeActive, GHApp.IsSteam);
                });
                if (serial != _keyBindingsPresetSerial)
                    return;
                _keyBindingsPreset = status;
                UpdateKeyBindingsPresetText();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void UpdateKeyBindingsPresetText()
        {
            KeyBindingsPresetLabel.Text = _keyBindingsPreset != null ? _keyBindingsPreset.Text(DefaultVIKeysSwitch.IsToggled) : "";
        }

        private void DefaultVIKeysSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            UpdateKeyBindingsPresetText();
        }

        private async void KeyBindingsButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                KeyBindingsButton.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                /* The screen reads and writes the Default Vi-Keys setting, so the switch's value is stored first */
                GHApp.DefaultVIKeys = DefaultVIKeysSwitch.IsToggled;
                Preferences.Set("DefaultVIKeys", DefaultVIKeysSwitch.IsToggled);
                KeyBindingsPage page = new KeyBindingsPage(_gamePage, Width, Height);
                _keyBindingsPageOpen = true;
                if (!await GHApp.TryPushModalPageAsync(page))
                {
                    _keyBindingsPageOpen = false;
                    KeyBindingsButton.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                _keyBindingsPageOpen = false;
                KeyBindingsButton.IsEnabled = true;
            }
        }
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (MessagePopup.IsPopupOpen)
            {
                /* Dismiss the popup rather than the page underneath it. */
                MessagePopup.ClosePopup();
                return false;
            }

            if (!_backPressed)
            {
                await ClosePageAsync(false);
            }
            return false;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            if (_keyBindingsPageOpen)
            {
                _keyBindingsPageOpen = false;
                KeyBindingsButton.IsEnabled = true;
                DefaultVIKeysSwitch.IsToggled = Preferences.Get("DefaultVIKeys", false);
            }
            UpdateKeyBindingsRowVisibility();
            RefreshKeyBindingsPreset();
#if GNH_MAUI && IOS
            // WORKAROUND(WA-IOS-0001): Liquid Glass flex pan recognizers lose taps on switches
            GnollHackM.Platforms.iOS.FlexGestureSuppressor.SetActive(true);
#endif
            _gamepadNavigator.Attach();
            GHGamepadService.StateChanged += SettingsGamepadService_StateChanged;
            RefreshSettingsHintStrip();
        }
        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            GHGamepadService.StateChanged -= SettingsGamepadService_StateChanged;
            SettingsHintCanvas.IsVisible = false;
            GHGamepadHintRenderer settingsHintRenderer = _settingsHintRenderer;
            _settingsHintRenderer = null;
            if (settingsHintRenderer != null)
                settingsHintRenderer.Dispose();
#if GNH_MAUI && IOS
            // WORKAROUND(WA-IOS-0001): Liquid Glass flex pan recognizers lose taps on switches
            GnollHackM.Platforms.iOS.FlexGestureSuppressor.SetActive(false);
#endif
            ShutDownGamepadPickerSelectors();
            _gamepadNavigator.Detach();
            GHScreenKeyboard.Hide();
        }

        private void VolumeSlider_ValueChanged(object sender, ValueChangedEventArgs e)
        {
            float generalVolume = (float)GeneralVolumeSlider.Value;
            float musicVolume = (float)MusicVolumeSlider.Value;
            float ambientVolume = (float)AmbientVolumeSlider.Value;
            float dialogueVolume = (float)DialogueVolumeSlider.Value;
            float effectsVolume = (float)EffectsVolumeSlider.Value;
            float uiVolume = (float)UIVolumeSlider.Value;

            //if (_doChangeVolume)
            //    GHApp.FmodService?.AdjustVolumes((float)GeneralVolumeSlider.Value, (float)MusicVolumeSlider.Value, (float)AmbientVolumeSlider.Value, (float)DialogueVolumeSlider.Value, (float)EffectsVolumeSlider.Value, (float)UIVolumeSlider.Value);
            if (_doChangeVolume)
            {
                /* Adjust first UI volumes */
                GHApp.FmodService?.AdjustUIVolumes(generalVolume, musicVolume, uiVolume);
                GHGame curGame = GHApp.CurrentGHGame;
                if (curGame != null)
                {
                    /* Game is ongoing, so ask GHGame to handle this */
                    curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetVolume, generalVolume, musicVolume, ambientVolume, dialogueVolume, effectsVolume, uiVolume));
                }
                else
                {
                    /* Adjust directly, since there's no game thread */
                    GHApp.FmodService?.AdjustGameVolumes(generalVolume, musicVolume, ambientVolume, dialogueVolume, effectsVolume, uiVolume);
                }
            }
        }

        private double _currentPageWidth = 0;
        private double _currentPageHeight = 0;
        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width != _currentPageWidth || height != _currentPageHeight)
            {
                _currentPageWidth = width;
                _currentPageHeight = height;

                lblHeader.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
                CloseButton.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
                SettingsHintCanvas.Margin = CloseButton.Margin;
            }
        }

        private void SimpleCmdLayoutSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            SimpleCommandBarButtonsLayout.IsVisible = e.Value;
            FullCommandBarButtonsLayout.IsVisible = !e.Value;
        }

        private async void XlogAccountButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                XlogAccountButton.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                GHApp.XlogReleaseAccount = XlogReleaseAccountSwitch.IsToggled;
                await GHApp.OpenBrowser(this, "GnollHack Account", new Uri(GHApp.XlogAccountAddress));
                XlogAccountButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                XlogAccountButton.IsEnabled = true;
            }
        }

        private string _customXlogAccountLink = "";
        private void CustomXlogAccountButton_Clicked(object sender, EventArgs e)
        {
            CustomXlogAccountButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            _linkButtonClicked = CustomXlogAccountButton;
            _linkLabel = CustomXlogAccountLinkLabel;
            _linkIndex = 1;
            TextCaption.Text = "Enter Custom Account Link:";
            TextEntry.Placeholder = "Enter the link here";
            TextEntry.Text = _customXlogAccountLink;
            TextEntry.IsEnabled = true;
            TextOkButton.IsEnabled = true;
            TextCancelButton.IsEnabled = true;
            TextGrid.IsVisible = true;
        }

        private string _customXlogPostLink = "";
        private void CustomXlogPostButton_Clicked(object sender, EventArgs e)
        {
            CustomXlogPostButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            _linkButtonClicked = CustomXlogPostButton;
            _linkLabel = CustomXlogPostLinkLabel;
            _linkIndex = 2;
            TextCaption.Text = "Enter Custom Post Link:";
            TextEntry.Placeholder = "Enter the link here";
            TextEntry.Text = _customXlogPostLink;
            TextEntry.IsEnabled = true;
            TextOkButton.IsEnabled = true;
            TextCancelButton.IsEnabled = true;
            TextGrid.IsVisible = true;
        }

        private async void XlogTestButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await XlogTestButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                XlogTestButton.IsEnabled = true;
            }
        }

        private async Task XlogTestButton_ClickedAsync(object sender, EventArgs e)
        {
            XlogTestButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            bool hasNoUserName = string.IsNullOrWhiteSpace(PostXlogUserNameEntry.Text);
            bool hasNoPassword = string.IsNullOrWhiteSpace(PostXlogPasswordEntry.Text);
            if (hasNoUserName || hasNoPassword)
            {
                PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                PopupTitleLabel.Text = "Credentials Not Set";
                PopupLabel.Text = (hasNoUserName && hasNoPassword ? "User name and password have" : hasNoUserName ? "User name has" : "Password has") +" not been set.";
                PopupOkButton.IsEnabled = true;
                PopupGrid.IsVisible = true;
            }
            else if (!GHApp.HasInternetAccess)
            {
                PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                PopupTitleLabel.Text = "No Internet Connection";
                PopupLabel.Text = "An internet connection is required to test the connection to GnollHack Server.";
                PopupOkButton.IsEnabled = true;
                PopupGrid.IsVisible = true;
            }
            else
            {
                XlogTestButton.TextColor = GHColors.Yellow;
                XlogTestButton.Text = "Wait";
                GHApp.XlogUserName = PostXlogUserNameEntry.Text;
                GHApp.XlogPassword = PostXlogPasswordEntry.Text;
                GHApp.XlogReleaseAccount = XlogReleaseAccountSwitch.IsToggled;
                GHApp.SetXlogUserNameVerified(false, null, null);
                GHApp.XlogCredentialsIncorrect = false;
                SendResult res = await GHApp.SendXLogEntry("", 1, 0, new List<GHPostAttachment>(), true);
                XlogTestButton.Text = "Test";
                if (res.IsSuccess)
                {
                    XlogTestButton.TextColor = GHColors.BrighterGreen;
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Connection Success";
                    PopupLabel.Text = "Connection to " + (GHApp.IsDebug && !GHApp.XlogReleaseAccount ? "Test " : "") + "GnollHack Server was successful." +
                        (res.HasHttpStatusCode && res.StatusCode != System.Net.HttpStatusCode.OK ? " Status Code: " + (int)res.StatusCode + " (" + res.StatusCode.ToString() + ")" : "");
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
                else if (res.StatusCode == System.Net.HttpStatusCode.Forbidden)
                {
                    XlogTestButton.TextColor = GHColors.Red;
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Login Failed";
                    PopupLabel.Text = "Logging in to " + (GHApp.IsDebug && !GHApp.XlogReleaseAccount ? "Test " : "") + "GnollHack Server failed. Check your user name and password.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
#if GNH_MAUI
                else if (res.StatusCode == System.Net.HttpStatusCode.Locked)
                {
                    XlogTestButton.TextColor = GHColors.Red;
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Locked Out";
                    PopupLabel.Text = "You have been locked out of your account on " + (GHApp.IsDebug && !GHApp.XlogReleaseAccount ? "Test " : "") + "GnollHack Server. Please contact customer support.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
#endif
                else
                {
                    XlogTestButton.TextColor = GHColors.Red;
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Connection Failed";
                    PopupLabel.Text = "Connection to " + (GHApp.IsDebug && !GHApp.XlogReleaseAccount ? "Test " : "") + "GnollHack Server failed." +
                        (res.HasHttpStatusCode ? " Status Code: " + (int)res.StatusCode + " (" + res.StatusCode.ToString() + ")" : "") +
                        (res.Message != null ? " Message: " + res.Message : "");
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
            }

            XlogTestButton.IsEnabled = true;
        }

        private void AllowBonesSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            PostBonesSwitch.IsEnabled = e.Value;
            //if (e.Value)
            //{
            //    PostBonesLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            //}
            //else
            //{
            //    PostBonesLabel.TextColor = GHColors.Gray;
            //}
            PostBonesSwitch_Toggled(sender, new ToggledEventArgs(PostBonesSwitch.IsToggled));
            SetTournamentModeLabelColors(TournamentSwitch.IsToggled);
        }

        private void PopupOkButton_Clicked(object sender, EventArgs e)
        {
            PopupOkButton.IsEnabled = false;
            PopupGrid.IsVisible = false;
            AppUtils.PlayButtonClickedSound();
            PopupOkButton.IsEnabled = true;
        }

        private void BonesListSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if(e.Value)
            {
                BonesAllowedUsersLabel.Text = "  Blacklist";
                BonesAllowedUsersEntry.Placeholder = "No users";
            }
            else
            {
                BonesAllowedUsersLabel.Text = "  Whitelist";
                BonesAllowedUsersEntry.Placeholder = "All users";
            }
        }

        private void PostBonesSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            bool val = e.Value && PostBonesSwitch.IsEnabled;
            BonesListSwitch.IsEnabled = val;
            BonesAllowedUsersEntry.IsEnabled = val;
            if (val)
            {
                BonesListLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                BonesAllowedUsersLabel.TextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            }
            else
            {
                BonesListLabel.TextColor = GHColors.Gray;
                BonesAllowedUsersLabel.TextColor = GHColors.Gray;
            }
        }

        private void RecordSwitch_Toggled(object sender, ToggledEventArgs e)
        {

        }

#if GNH_MAUI
        private void RecordLabel_TapGestureRecognizer_Tapped(object sender, TappedEventArgs e)
#else
        private void RecordLabel_TapGestureRecognizer_Tapped(object sender, EventArgs e)
#endif
        {
            if(RecordSwitch.IsEnabled)
            {
                string text = RecordLabel.Text;
                if (!string.IsNullOrEmpty(text) && _settingDescriptions.ContainsKey(text))
                {
                    ShowSettingInfoPopup(text, _settingDescriptions[text].Description);
                }
            }
            else
            {
                if(_gamePage != null)
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Toggling Recording Disallowed";
                    PopupLabel.Text = "Toggling recording on and off is disallowed during the game. Save the game first and then change the setting from the main screen.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
                else
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Insufficient Disk Space";
                    PopupLabel.Text = string.Format("There is too little free disk space for switching on game recording ({0:0.00} GB). Please consider freeing disk space on your device.", (double)GHApp.PlatformService.GetDeviceFreeDiskSpaceInBytes() / (1024 * 1024 * 1024));
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
            }
        }

#if GNH_MAUI
        private void GZipLabel_TapGestureRecognizer_Tapped(object sender, TappedEventArgs e)
#else
        private void GZipLabel_TapGestureRecognizer_Tapped(object sender, EventArgs e)
#endif
        {
            if (GZipSwitch.IsEnabled || _gamePage == null)
            {
                string text = GZipLabel.Text;
                if (!string.IsNullOrEmpty(text) && _settingDescriptions.ContainsKey(text))
                {
                    ShowSettingInfoPopup(text, _settingDescriptions[text].Description);
                }
            }
            else
            {
                if (_gamePage != null)
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Changing Replay Compression Disallowed";
                    PopupLabel.Text = "Changing the replay compression format is disallowed during the game. Save the game first and then change the setting from the main screen.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
            }
        }
        private void GZipSwitch_Toggled(object sender, ToggledEventArgs e)
        {

        }

        private string _customCloudStorageConnectionString = "";
        private void CustomCloudStorageButton_Clicked(object sender, EventArgs e)
        {
            CustomCloudStorageButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            _linkButtonClicked = CustomCloudStorageButton;
            _linkLabel = CustomCloudStorageLabel;
            _linkIndex = 3;
            TextCaption.Text = "Enter Custom Connection String:";
            TextEntry.Placeholder = "Enter the string here";
            TextEntry.Text = _customCloudStorageConnectionString;
            TextEntry.IsEnabled = true;
            TextOkButton.IsEnabled = true;
            TextCancelButton.IsEnabled = true;
            TextGrid.IsVisible = true;
        }

        private bool _isManualTogglingEnabled = false;

        private void GPUSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            //FixRectsSwitch.IsEnabled = e.Value;
            //FixRectsLabel.TextColor = e.Value ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            DisableAuxGPUSwitch.IsEnabled = e.Value;
            DisableAuxGPULabel.TextColor = e.Value ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            MipMapSwitch.IsEnabled = e.Value;
            MipMapLabel.TextColor = e.Value ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            SurfaceViewSwitch.IsEnabled = e.Value && _gamePage == null;
            SurfaceViewLabel.TextColor = e.Value && _gamePage == null ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
            bool metalEnabled = GHApp.IsMetalRenderingStartupSetting || (e.Value && _gamePage == null && !GHApp.IsMetalRenderingForced);
            MetalSwitch.IsEnabled = metalEnabled;
            MetalLabel.TextColor = metalEnabled ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;

            if (_isManualTogglingEnabled)
            {
                if (e.Value && !GHApp.IsGPUDefault)
                {
                    PopupTitleLabel.TextColor = GHColors.Orange;
                    PopupTitleLabel.Text = "Unstable GPU Acceleration";
                    PopupLabel.Text = "Your device has been detected as potentially causing crashes when GPU acceleration is switched on. Proceed with care.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
                if (ScreenResolutionGrid.IsVisible)
                {
                    GHApp.UpdateRecommendedScreenResolution(e.Value);
                    _isManualTogglingEnabled = false;
                    int selIdx = ScreenResolutionPicker.SelectedIndex;
                    ScreenResolutionPicker.ItemsSource = null;
                    ScreenResolutionPicker.ItemsSource = GHApp.ScreenResolutionItems;
                    if (selIdx >= 0 && selIdx < ScreenResolutionPicker.ItemsSource.Count)
                        ScreenResolutionPicker.SelectedIndex = selIdx;
                    _isManualTogglingEnabled = true;
                    ScreenResolutionPicker_SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        private void PrimaryGPUCachePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_isManualTogglingEnabled && PrimaryGPUCachePicker.SelectedIndex > 1 && PrimaryGPUCachePicker.ItemsSource != null && PrimaryGPUCachePicker.SelectedIndex < PrimaryGPUCachePicker.ItemsSource.Count)
            {
                object item = PrimaryGPUCachePicker.ItemsSource[PrimaryGPUCachePicker.SelectedIndex];
                if (item != null && item is CacheSizeItem)
                {
                    CacheSizeItem c = (CacheSizeItem)item;
                    if (c.Size >= (long)(GHApp.TotalMemory / 2))
                    {
                        PopupTitleLabel.TextColor = GHColors.Orange;
                        PopupTitleLabel.Text = "High GPU Cache";
                        PopupLabel.Text = "Setting primary GPU cache to a high level may potentially crash the game.";
                        PopupOkButton.IsEnabled = true;
                        PopupGrid.IsVisible = true;
                    }
                }
            }
        }

        private void SecondaryGPUCachePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_isManualTogglingEnabled && SecondaryGPUCachePicker.SelectedIndex > 1 && SecondaryGPUCachePicker.ItemsSource != null && SecondaryGPUCachePicker.SelectedIndex < SecondaryGPUCachePicker.ItemsSource.Count)
            {
                object item = SecondaryGPUCachePicker.ItemsSource[SecondaryGPUCachePicker.SelectedIndex];
                if (item != null && item is CacheSizeItem)
                {
                    CacheSizeItem c = (CacheSizeItem)item;
                    if (c.Size >= (long)(GHApp.TotalMemory / 2))
                    {
                        PopupTitleLabel.TextColor = GHColors.Orange;
                        PopupTitleLabel.Text = "High GPU Cache";
                        PopupLabel.Text = "Setting secondary GPU cache to a high level may potentially crash the game.";
                        PopupOkButton.IsEnabled = true;
                        PopupGrid.IsVisible = true;
                    }
                }
            }
        }

        /* The GPU cache level each picker showed when populated; long.MinValue when none */
        private long _primaryGPUCacheShownSize = long.MinValue;
        private long _secondaryGPUCacheShownSize = long.MinValue;

        /* Selects the stored level, capped at the largest size the picker offers; returns the size shown */
        private long SelectGPUCacheLevel(Picker picker, long storedLevel, bool isSecondary)
        {
            List<CacheSizeItem> list = picker.ItemsSource as List<CacheSizeItem>;
            if (list == null || list.Count == 0)
                return long.MinValue;
            long level = GHApp.ClampGPUCacheLevel(storedLevel, list, isSecondary);
            foreach (CacheSizeItem c in list)
            {
                if (c.Size == level)
                {
                    picker.SelectedItem = c;
                    return level;
                }
            }
            return long.MinValue;
        }

#if GNH_AVALONIA && MACOS
        /* The Metal Rendering setting the process started with: 1 or 0, -1 until the first settings page has read it,
           which happens before any save can change it */
        private static int _metalRenderingAtStartup = -1;
#endif

        private void MetalSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            /* On macOS the backend does not limit the GPU cache sizes, and the setting is read at startup */
            if (GHApp.IsMetalRenderingStartupSetting)
            {
#if GNH_AVALONIA && MACOS
                if (_isManualTogglingEnabled && _metalRenderingAtStartup >= 0 && e.Value != (_metalRenderingAtStartup != 0))
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Restart Required";
                    PopupLabel.Text = "Please restart GnollHack for the changes in Metal Rendering to take effect.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
#endif
                return;
            }
            if (_isManualTogglingEnabled)
                RefreshGPUCachePickers(e.Value);
        }

        /* Shows the GPU cache levels that the given backend offers; nothing is applied until the settings are saved */
        private void RefreshGPUCachePickers(bool metal)
        {
            GPUCacheLimits limits = GHApp.ComputeGPUCacheLimits(metal);
            _isManualTogglingEnabled = false;
            PrimaryGPUCachePicker.ItemsSource = null;
            PrimaryGPUCachePicker.ItemsSource = GHApp.GetGPUCacheSizeList(limits, false);
            SecondaryGPUCachePicker.ItemsSource = null;
            SecondaryGPUCachePicker.ItemsSource = GHApp.GetGPUCacheSizeList(limits, true);
            _primaryGPUCacheShownSize = SelectGPUCacheLevel(PrimaryGPUCachePicker, Preferences.Get("PrimaryGPUCacheLimit", -2L), false);
            _secondaryGPUCacheShownSize = SelectGPUCacheLevel(SecondaryGPUCachePicker, Preferences.Get("SecondaryGPUCacheLimit", -2L), true);
            _isManualTogglingEnabled = true;
        }

        private void ShowTournamentInfoPopup()
        {
            PopupTitleLabel.TextColor = GHColors.Orange;
            PopupTitleLabel.Text = "Tournament Mode";
            PopupLabel.Text = "Use Tournament Mode only when playing in a tournament." + Environment.NewLine + Environment.NewLine + "Tournament Mode will force on Post Game Progress, Post Top Scores, Allow Ghost Levels, Share Bones Files, " + 
                (SaveFileTrackingGrid.IsVisible ? "Save File Tracking, " : "") + 
                "Record Game, and Auto-Upload to Cloud settings. The mode will also disable all special game play modes, custom links, and custom webhooks." + 
                (GHApp.XlogUserNameVerified ? "" : Environment.NewLine + Environment.NewLine + 
                "Please make sure that your user name and password for Server Posting are verified before proceeding.");
            PopupOkButton.IsEnabled = true;
            PopupGrid.IsVisible = true;
        }

        private void TournamentSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if(e.Value && !GHApp.TournamentMode)
            {
                ShowTournamentInfoPopup();
            }
            GHApp.TournamentMode = e.Value;
            SetTournamentModeLabelColors(e.Value);
            UpdateAutoUploadReplaysEnabled();
        }

        private void PostXlogCredentialEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateAutoUploadReplaysEnabled();
        }

        /* Auto-Upload to Cloud is usable with a custom storage outside tournament mode, or with an account; the toggle itself is kept */
        private void UpdateAutoUploadReplaysEnabled()
        {
            bool isTournament = TournamentSwitch.IsToggled;
            bool canUpload = GHCloudRules.CanUploadReplays(_customCloudStorageConnectionString, isTournament,
                PostXlogUserNameEntry.Text, PostXlogPasswordEntry.Text);
            AutoUploadReplaysSwitch.IsEnabled = canUpload;
            Color normalColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            Color onColor = GHApp.DarkMode ? GHColors.LightGreen : GHColors.Green;
            AutoUploadReplaysLabel.TextColor = canUpload ? (isTournament ? onColor : normalColor) : GHColors.Gray;
        }

        private void PostDiagnosticDataSwitch_Toggled(object sender, ToggledEventArgs e)
        {
#if !SENTRY
            if (e.Value && !GHApp.PostingDiagnosticData && GHApp.IsiOS)
            {
                PopupTitleLabel.TextColor = GHColors.Orange;
                PopupTitleLabel.Text = "Share With App Developers";
                PopupLabel.Text = "To enable us to get information on app crashes, please make sure that also Share With App Developers is on in the Setting app under Privacy -> Analytics.";
                PopupOkButton.IsEnabled = true;
                PopupGrid.IsVisible = true;
            }
#endif
        }

        private void DarkModeSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (_isManualTogglingEnabled)
            {
                GHApp.DarkMode = e.Value;
                SetDarkMode(e.Value);
                bkgView.InvalidateSurface();
                lblHeader.TextColor = e.Value ? GHColors.White : GHColors.Black;
                SetChildrenDarkModeTextColor(RootLayout, e.Value);
                if (e.Value)
                {
                    PopupFrame.BackgroundColor = GHColors.MsgBoxDarkModeBkgColor;
                    PickerListFrame.BackgroundColor = GHColors.MsgBoxDarkModeBkgColor;
                }
                else
                {
                    PopupFrame.BackgroundColor = GHColors.MsgBoxLightModeBkgColor;
                    PickerListFrame.BackgroundColor = GHColors.MsgBoxLightModeBkgColor;
                }
                TextFrame.BackgroundColor = GetTextFrameBackgroundColor(e.Value);
                MessagePopup.UpdateDarkMode();

                if (_gameMenuPage != null)
                {
                    _gameMenuPage.UpdateDarknessMode();
                }
            }
        }

        /* Black would only darken the Dark Mode marble behind the page, so the frame takes the message box color */
        private static Color GetTextFrameBackgroundColor(bool isDarkMode)
        {
            return isDarkMode ? GHColors.MsgBoxDarkModeBkgColor : GHColors.MsgBoxLightModeBkgColorSemiTransparent;
        }

        private void TextEntry_Completed(object sender, EventArgs e)
        {
            if (TextOkButton.IsEnabled)
            {
                TextOkButton_Clicked(sender, e);
            }
        }

        private void TournamentLabel_TapGestureRecognizer_Tapped(object sender, EventArgs e)
        {
            ShowTournamentInfoPopup();
        }

        private void WindowedModeSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if(_isManualTogglingEnabled)
            {
                bool oldValue = GHApp.WindowedMode;
                if (oldValue != e.Value)
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Restart Required";
                    PopupLabel.Text = "Please restart GnollHack for the changes in Windowed Mode to take effect.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
            }
        }

        private void MipMapSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (_isManualTogglingEnabled)
            {
                bool oldValue = GHApp.UseMipMap;
                if (oldValue != e.Value)
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.CLR_ORANGE, 0, false, true);
                    PopupTitleLabel.Text = "Resource Usage Warning";
                    //ulong memreq = GHConstants.UseMipMapThresholdInBytes / 1024 / 1024;
                    //ulong mem = GHApp.TotalMemory / 1024 / 1024;
                    PopupLabel.Text = "Changing the mipmap setting may require more memory or CPU power than normal.";
                    //"It is recommended for the device to have at least " + 
                    //    memreq + " MB of memory. Your device has " + mem + " MB of memory.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
            }
        }

        //protected override bool OnBackButtonPressed()
        //{
        //    return true;
        //}

        private void SaveFileTrackingSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if(_isManualTogglingEnabled)
            {
                UpdateServerPostingEnabled(e.Value);
            }
        }

        private void UpdateServerPostingEnabled(bool trackSaveFiles) 
        {
            if(SaveFileTrackingGrid.IsVisible)
            {
                PostXlogUserNameEntry.IsEnabled = trackSaveFiles;
                PostXlogPasswordEntry.IsEnabled = trackSaveFiles;
                PostXlogSwitch.IsEnabled = trackSaveFiles;
                PostReplaysSwitch.IsEnabled = trackSaveFiles;
                PostBonesSwitch.IsEnabled = trackSaveFiles;
                BonesListSwitch.IsEnabled = trackSaveFiles;
                BonesAllowedUsersEntry.IsEnabled = trackSaveFiles;
                ForcePostBonesSwitch.IsEnabled = trackSaveFiles;

                Color labelColor = trackSaveFiles ? (GHApp.DarkMode ? GHColors.White : GHColors.Black) : GHColors.Gray;
                PostXlogUserNameLabel.TextColor = labelColor;
                PostXlogPasswordLabel.TextColor = labelColor;
                PostXlogLabel.TextColor = labelColor;
                PostReplaysLabel.TextColor = labelColor;
                PostBonesLabel.TextColor = labelColor;
                BonesListLabel.TextColor = labelColor;
                BonesAllowedUsersLabel.TextColor = labelColor;
                ForcePostBonesLabel.TextColor = labelColor;

                if (trackSaveFiles)
                {
                    AllowBonesSwitch_Toggled(null, new ToggledEventArgs(AllowBonesSwitch.IsToggled));
                    BonesListSwitch_Toggled(null, new ToggledEventArgs(BonesListSwitch.IsToggled));
                }
            }
        }

        private void DebugPostChannelSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            GHApp.DebugPostChannel = e.Value;
        }

        private void ScreenResolutionPicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_isManualTogglingEnabled && ScreenResolutionGrid.IsVisible && ScreenResolutionPicker.SelectedIndex >= 0)
            {
                ScreenResolutionItem item = ScreenResolutionPicker.SelectedItem as ScreenResolutionItem;
                if (item != null)
                {
                    GHApp.CustomScreenResolutionWidth = item.Width;
                    GHApp.CustomScreenResolutionHeight = item.Height;
                    GHApp.CustomScreenResolutionRefreshRate = item.RefreshRate;
                    GHApp.CustomScreenResolutionPriority = item.ListPriority;
                    if (item.ListPriority == 2 || item.Width == 0 || item.Height == 0 || item.RefreshRate == 0)
                        GHApp.RevertScreenResolution();
                    else
                        GHApp.ChangeScreenResolution(item.Width, item.Height, item.RefreshRate);
                    UpdateDefaultMapRefreshRate();
                }
            }
        }

        private void PlatformRenderLoopSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (_isManualTogglingEnabled)
            {
                UpdateDefaultMapRefreshRate();
                if (GHApp.IsAndroid && !e.Value && (GHApp.PlatformService?.IsRemoveAnimationsOn() ?? false))
                {
                    string animationSettingName = GHApp.OneUIAnimationSettingName;
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Invalid Animation Settings";
                    PopupLabel.Text = "GnollHack has detected animation settings that are incompatible with Platform Render Loop being turned off."
                            + (GHApp.IsSamsung ? " In the Android Settings app, please switch off \"" + animationSettingName + "\" under Accessibility > Visibility Enhancements." : " In the Android settings app, please adjust the value of \"Animator duration scale\" to 1x under Developer Options > Animator duration scale.");
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
            }
        }

        private void Edge2EdgeSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            if (_isManualTogglingEnabled)
            {
                //UpdateEdge2EdgeOnAllPages(e.Value);
                bool oldValue = GHApp.Edge2Edge;
                if (oldValue != e.Value)
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupTitleLabel.Text = "Restart Required";
                    PopupLabel.Text = "Please restart GnollHack for the changes in Edge to Edge to take effect.";
                    PopupOkButton.IsEnabled = true;
                    PopupGrid.IsVisible = true;
                }
            }
        }

        private void UpdateEdge2EdgeOnAllPages(bool newValue)
        {
            bool oldEdge2Edge = GHApp.Edge2Edge;
            if (oldEdge2Edge != newValue)
            {
                GHApp.Edge2Edge = newValue;
                if (GHApp.Navigation?.ModalStack?.Count > 0)
                {
                    foreach (var page in GHApp.Navigation.ModalStack)
                    {
                        if (page is CustomContentPage customPage)
                        {
                            customPage?.SetEdge2Edge(newValue);
                        }
                    }
                }
                _mainPage?.SetEdge2Edge(newValue);
            }
        }
        private void UpdateDarkModeOnAllPages(bool newValue)
        {
            bool oldDarkMode = GHApp.DarkMode;
            if (oldDarkMode != newValue)
            {
                GHApp.DarkMode = newValue;
                if (GHApp.Navigation?.ModalStack?.Count > 0)
                {
                    foreach (var page in GHApp.Navigation.ModalStack)
                    {
                        if (page is CustomContentPage customPage)
                        {
                            customPage?.SetDarkMode(newValue);
                        }
                    }
                }
                _mainPage?.SetDarkMode(newValue);
            }
        }

        /* Gamepad focus: the setting rows in layout order with the section headings as LB/RB stops, Close last. A
           row's switch, picker, slider, text field or buttons take the focus, the row being tinted; X shows the
           row's explanation as tapping its label does, and B saves and closes as Escape does. Overlays: the info
           popup above the link editor; the wait overlay swallows input. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        /* The text field whose check stopped the last close, or null */
        private View _closeCheckFailedView = null;

        private const double GamepadSectionHeadingMinFontSize = 20.0;
        private const double GamepadSliderStep = 0.05;

        private void InitializeGamepadNavigation()
        {
            _gamepadNavigator.IsBusy = () => WaitLayout.IsVisible;

            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            AddGamepadSettingRows(RootLayout, main);
            main.AddButton(CloseButton);
            main.ScrollView = MainScrollView;
            main.Back = GamepadClosePage;

            /* PopupGrid lies above TextGrid, and the key handler checks it first */
            GHGamepadPageNavigator.Layer layer = _gamepadNavigator.AddOverlay(() => PopupGrid.IsVisible);
            layer.AddButton(PopupOkButton);
            layer.Back = () =>
            {
                if (PopupOkButton.IsEnabled && PopupOkButton.IsVisible)
                    PopupOkButton_Clicked(PopupOkButton, EventArgs.Empty);
                return true;
            };

            layer = _gamepadNavigator.AddOverlay(() => TextGrid.IsVisible);
            layer.AddEntry(TextEntry, null, GHScreenKeyboardMode.SingleLine);
            layer.AddButton(TextOkButton);
            layer.AddButton(TextCancelButton);
            layer.SetInitialFocus(TextEntry);
            layer.HorizontalMoves = true;
            layer.Back = () =>
            {
                if (TextCancelButton.IsEnabled)
                    TextCancelButton_Clicked(TextCancelButton, EventArgs.Empty);
                return true;
            };

            InitializePickerListNavigation();

            /* The overlays open and close from many handlers; the focus follows at once */
            PopupGrid.PropertyChanged += GamepadOverlay_PropertyChanged;
            TextGrid.PropertyChanged += GamepadOverlay_PropertyChanged;
            WaitLayout.PropertyChanged += GamepadOverlay_PropertyChanged;

            main.FocusInitial();
        }

        private void GamepadOverlay_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PopupGrid.IsVisible))
                _gamepadNavigator.RefreshVisuals();
        }

        /* The rows under container in layout order: a section heading becomes a section stop, a row Grid its
           controls, and a StackLayout is walked in place; other labels are descriptions and are skipped */
        private void AddGamepadSettingRows(View container, GHGamepadPageNavigator.Layer layer)
        {
            foreach (View child in GetGamepadLayoutChildren(container))
            {
                Label heading = child as Label;
                if (heading != null)
                {
                    if (heading.FontSize >= GamepadSectionHeadingMinFontSize)
                        layer.AddSectionStop(heading);
                    continue;
                }
                Grid row = child as Grid;
                if (row != null)
                {
                    AddGamepadSettingRow(row, layer);
                    continue;
                }
                if (child is StackLayout)
                    AddGamepadSettingRows(child, layer);
            }
        }

        /* A row's label is its first Label; its controls are those directly in the row or inside its
           StackLayouts. Buttons of one row are reached from each other with Left/Right. A row without a known
           control adds nothing. */
        private void AddGamepadSettingRow(Grid row, GHGamepadPageNavigator.Layer layer)
        {
            Label label = null;
            List<View> controls = new List<View>();
            CollectGamepadRowViews(row, ref label, controls);
            Action info = GetGamepadRowInfoAction(label);

            List<CustomImageButton> buttons = new List<CustomImageButton>();
            foreach (View control in controls)
            {
                if (control is Switch)
                    layer.AddSwitch((Switch)control, row, info);
                else if (control is Picker)
                {
                    Picker picker = (Picker)control;
                    layer.AddPicker(picker, row, info, () => OpenGamepadPickerSelector(picker, label));
                }
                else if (control is Slider)
                    layer.AddSlider((Slider)control, row, GamepadSliderStep, info);
                else if (control is Entry)
                    layer.AddEntry((Entry)control, row, GHScreenKeyboardMode.SingleLine, info);
                else if (control is CustomImageButton)
                    buttons.Add((CustomImageButton)control);
            }

            int i;
            for (i = 0; i < buttons.Count; i++)
            {
                CustomImageButton button = buttons[i];
                GHGamepadFocusList.EntryOptions options = new GHGamepadFocusList.EntryOptions();
                options.Secondary = info;
                if (buttons.Count > 1)
                {
                    int index = i;
                    options.Adjust = (dir) => FocusGamepadRowButton(layer, buttons, index, dir);
                }
                layer.Add(button, button.PerformClick, null, null, options);
            }
        }

        private static void CollectGamepadRowViews(View container, ref Label label, List<View> controls)
        {
            foreach (View child in GetGamepadLayoutChildren(container))
            {
                if (child is Label)
                {
                    if (label == null)
                        label = (Label)child;
                }
                else if (child is Switch || child is Picker || child is Slider || child is Entry
                    || child is CustomImageButton)
                {
                    controls.Add(child);
                }
                else if (child is StackLayout)
                {
                    CollectGamepadRowViews(child, ref label, controls);
                }
            }
        }

        /* Left/Right on a row's button: the nearest available button of the row in that direction, if any */
        private static void FocusGamepadRowButton(GHGamepadPageNavigator.Layer layer, List<CustomImageButton> buttons,
            int index, int dir)
        {
            int k;
            for (k = index + dir; k >= 0 && k < buttons.Count; k += dir)
            {
                if (GHGamepadPageNavigator.IsViewAvailable(buttons[k]))
                {
                    layer.Focus.SetFocus(buttons[k]);
                    return;
                }
            }
        }

        private static List<View> GetGamepadLayoutChildren(View container)
        {
            List<View> result = new List<View>();
#if GNH_MAUI
            Microsoft.Maui.Controls.Layout layout = container as Microsoft.Maui.Controls.Layout;
#else
            Xamarin.Forms.Layout<View> layout = container as Xamarin.Forms.Layout<View>;
#endif
            if (layout == null)
                return result;
            foreach (object child in layout.Children)
            {
                View view = child as View;
                if (view != null)
                    result.Add(view);
            }
            return result;
        }

        /* What tapping the label shows: the labels with their own tap handlers, else the setting's explanation for
           the labels SetupSettingLabels sets up; null if none */
        private Action GetGamepadRowInfoAction(Label label)
        {
            if (label == null)
                return null;
            if (ReferenceEquals(label, TournamentLabel))
                return ShowTournamentInfoPopup;
            if (ReferenceEquals(label, RecordLabel))
                return () => RecordLabel_TapGestureRecognizer_Tapped(RecordLabel, null);
            if (ReferenceEquals(label, GZipLabel))
                return () => GZipLabel_TapGestureRecognizer_Tapped(GZipLabel, null);
            if (GetSettingInfoKey(label) == null)
                return null;
            return () =>
            {
                string key = GetSettingInfoKey(label);
                if (key != null)
                    ShowSettingInfoPopup(key, _settingDescriptions[key].Description);
            };
        }

        /* The label's current text if it has an explanation and the size SetupSettingLabels requires, else null */
        private string GetSettingInfoKey(Label label)
        {
            string text = label.Text?.Trim();
            if (string.IsNullOrEmpty(text) || !_settingDescriptions.ContainsKey(text))
                return null;
            if (label.FontSize < SaveStyleLabel.FontSize || label.FontSize > GPULabel.FontSize)
                return null;
            return text;
        }

        /* B on the main layer: Escape's save and close; a failed check moves the focus to its row */
        private bool GamepadClosePage()
        {
            if (!CloseButton.IsEnabled)
                return true;
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    if (!CloseButton.IsEnabled)
                        return;
                    await ClosePageAsync(true);
                    if (!_backPressed)
                        FocusGamepadOnFailedCheck();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            });
            return true;
        }

        /* The focus is shown when the overlay that a failed check may open has closed */
        private void FocusGamepadOnFailedCheck()
        {
            View view = _closeCheckFailedView;
            _closeCheckFailedView = null;
            if (view == null || !GHGamepadPageNavigator.IsViewAvailable(view))
                return;
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.Focus.SetFocus(view);
            if (PopupGrid.IsVisible || TextGrid.IsVisible)
                main.Focus.ClearVisuals();
            else
                _gamepadNavigator.RefreshVisuals();
        }

        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            return TryHandleGamepadPickerButton(e) || _gamepadNavigator.HandleButton(e);
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            RefreshSettingsHintStrip();
            if (UpdateGamepadPickerSticks(sticks, dtSeconds))
                _gamepadNavigator.UpdateSticks(sticks, dtSeconds);
        }

        /* The page's hint strip, in the Close button's place: while the controller is the active input the button is
           hidden and B closes the page, and the strip shows unless an overlay with its own controls is open */
        private const double SettingsHintRowHeight = 40.0;      /* the strip's line at 100% Hint Size */
        private const float SettingsHintFontSize = 13f;         /* the hint strip's label size */
        private const int SettingsHintMinimumCount = 3;         /* hints kept when dropping ones that do not fit */
        private readonly List<GHGamepadHint> _settingsHints = new List<GHGamepadHint>();
        private readonly List<GHGamepadHint> _settingsPaintHints = new List<GHGamepadHint>();
        private GHGamepadHintRenderer _settingsHintRenderer;

        private void SettingsGamepadService_StateChanged()
        {
            RefreshSettingsHintStrip();
        }

        private void RefreshSettingsHintStrip()
        {
            bool active = GHGamepadService.IsActive;
            double closeOpacity = active ? 0.0 : 1.0;
            if (CloseButton.Opacity != closeOpacity)
                CloseButton.Opacity = closeOpacity;
            if (CloseButton.InputTransparent != active)
                CloseButton.InputTransparent = active;

            bool show = active && !PickerListGrid.IsVisible && !PickerRadialCanvas.IsVisible && !PopupGrid.IsVisible
                && !TextGrid.IsVisible && !WaitLayout.IsVisible && !MessagePopup.IsPopupOpen && !GHFileDialogHost.IsOpen;
            if (show && _settingsHints.Count == 0)
            {
                _settingsHints.Add(new GHGamepadHint(GHGamepadButton.A, "Select", false));
                _settingsHints.Add(new GHGamepadHint(GHGamepadButton.X, "Description", false));
                _settingsHints.Add(new GHGamepadHint(GHGamepadButton.B, "Close", false));
                _settingsHints.Add(GHGamepadHint.Pair(GHGamepadButton.LB, GHGamepadButton.RB, "Section"));
                _settingsHints.Add(GHGamepadHint.Pair(GHGamepadButton.LT, GHGamepadButton.RT, "Top/Bottom"));
            }
            double hintHeight = Math.Max(CloseButton.HeightRequest, Math.Round(SettingsHintRowHeight * GHApp.GamepadHintScale));
            if (SettingsHintCanvas.HeightRequest != hintHeight)
                SettingsHintCanvas.HeightRequest = hintHeight;
            if (SettingsHintCanvas.IsVisible != show)
            {
                SettingsHintCanvas.IsVisible = show;
                if (show)
                    SettingsHintCanvas.InvalidateSurface();
            }
        }

        /* One line centered in the Close button's place, dropping the last hints while the row needs two lines */
        private void SettingsHintCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKCanvas canvas = e.Surface.Canvas;
            canvas.Clear(SKColors.Transparent);
            if (_settingsHints.Count == 0)
                return;
            if (_settingsHintRenderer == null)
            {
                GHGamepadHintRenderer created = new GHGamepadHintRenderer();
                created.LabelTypeface = GHApp.LatoRegular;
                created.BoldTypeface = GHApp.LatoBold;
                _settingsHintRenderer = created;
            }
            GHGamepadHintRenderer renderer = _settingsHintRenderer;
            int pixelWidth = e.Info.Width;
            int pixelHeight = e.Info.Height;
            double dipWidth = SettingsHintCanvas.Width;
            float scale;
            if (dipWidth > 0 && pixelWidth > 0)
                scale = (float)(pixelWidth / dipWidth);
            else
                scale = GHApp.DisplayDensity > 0 ? GHApp.DisplayDensity : 1.0f;

            renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
            float baseFontSize = SettingsHintFontSize * scale;
            float fontSize = baseFontSize * GHApp.GamepadHintScale;
            float maxWidth = pixelWidth - 2f * fontSize * GHGamepadHintRenderer.BackingPadOfFont;
            GHGamepadStyle style = GHGamepadService.Style;
            _settingsPaintHints.Clear();
            _settingsPaintHints.AddRange(_settingsHints);
            renderer.LayoutRow(_settingsPaintHints, style, fontSize, maxWidth);
            while (renderer.LineCount > 1 && _settingsPaintHints.Count > SettingsHintMinimumCount)
            {
                _settingsPaintHints.RemoveAt(_settingsPaintHints.Count - 1);
                renderer.LayoutRow(_settingsPaintHints, style, fontSize, maxWidth);
            }
            if (renderer.LineCount > 1)
                renderer.LayoutRowWithin(_settingsPaintHints, style, fontSize, baseFontSize, maxWidth, 1);
            if (renderer.LineCount == 0)
                return;

            float bottomY = pixelHeight * 0.5f + renderer.RowHeight * 0.5f;
            renderer.DrawRow(canvas, _settingsPaintHints, style, pixelWidth * 0.5f, bottomY, 1.0f, true);
        }

        public bool SendGamepadButtonToPopup(GHGamepadButtonEvent e) => MessagePopup.HandleGamepadButton(e);

        /* IMessagePopupPage implementation */
        public bool IsPopupOpen => MessagePopup.IsPopupOpen;
        public void ClosePopup() => MessagePopup.ClosePopup();
        public bool SendKeyToPopup(int key, bool isCtrl, bool isMeta) => MessagePopup.SendKeyToPopup(key, isCtrl, isMeta);
        public bool SendSpecialKeyToPopup(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift) => MessagePopup.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);
        public Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
#if GNH_MAUI
            Color titleColor = null,
#else
            Color? titleColor = null,
#endif
            bool acceptEnterSpaceForOkCancel = false) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
    }
}
