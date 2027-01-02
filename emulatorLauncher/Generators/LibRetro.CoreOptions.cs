using EmulatorLauncher.Common;
using EmulatorLauncher.Common.EmulationStation;
using EmulatorLauncher.Common.FileFormats;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using static EmulatorLauncher.Mame64Generator;
using static EmulatorLauncher.PadToKeyboard.SendKey;

namespace EmulatorLauncher.Libretro
{
    partial class LibRetroGenerator : Generator
    {
        private bool _coreVideoDriverForce = false;
        private bool _isWidescreen;

        /// <summary>
        /// Method to get the Core Name as RetroArch uses it when creating config folders or remap files.
        /// </summary>
        /// <param name="core"></param>
        /// <returns></returns>
        public static string GetCoreName(string core)
        {
            var coreNames = new Dictionary<string, string>()
            {
                { "2048", "2048" },
                { "3dengine", "3DEngine" },
                { "4do", "4DO" },
                { "81", "EightyOne" },
                { "a5200", "a5200" },
                { "advanced_tests", "Advanced Test" },
                { "amiarcadia", "AmiArcadia" },
                { "amiberry", "Amiberry" },
                { "anarch", "anarch" },
                { "anybor", "AnyBOR" },
                { "applewin", "AppleWin" },
                { "ardens", "Ardens" },
                { "arduous", "arduous" },
                { "atari800", "Atari800" },
                { "azahar", "Azahar" },
                { "b2", "b2" },
                { "bennugd", "BennuGD" },
                { "bk", "bk" },
                { "blastem", "BlastEm" },
                { "bluemsx", "blueMSX" },
                { "bnes", "bnes/higan" },
                { "boom3", "boom3" },
                { "bsnes2014_accuracy", "bsnes 2014 Accuracy" },
                { "bsnes2014_balanced", "bsnes 2014 Balanced" },
                { "bsnes2014_performance", "bsnes 2014 Performance" },
                { "bsnes_cplusplus98", "bsnes C++98 (v085)" },
                { "bsnes_hd_beta", "bsnes-hd beta" },
                { "bsnes", "bsnes" },
                { "bsnes-jg", "bsnes-jg" },
                { "bsnes_mercury_accuracy", "bsnes-mercury Accuracy" },
                { "bsnes_mercury_balanced", "bsnes-mercury Balanced" },
                { "bsnes_mercury_performance", "bsnes-mercury Performance" },
                { "cannonball", "Cannonball" },
                { "cap32", "cap32" },
                { "cdi2015", "Philips CDi 2015" },
                { "cemu", "Cemu" },
                { "chailove", "ChaiLove" },
                { "citra2018", "Citra 2018" },
                { "citra_canary", "Citra Canary/Experimental" },
                { "citra", "Citra" },
                { "craft", "Craft" },
                { "crocods", "crocods" },
                { "cruzes", "Cruzes" },
                { "daphne", "Daphne" },
                { "desmume2015", "DeSmuME 2015" },
                { "desmume", "DeSmuME" },
                { "dice", "dice" },
                { "dinothawr", "Dinothawr" },
                { "directxbox", "DirectXBox" },
                { "dolphin_launcher", "Dolphin Launcher" },
                { "dolphin", "dolphin-emu" },
                { "dosbox_core", "DOSBox-core" },
                { "dosbox", "DOSBox" },
                { "dosbox_pure", "DOSBox-pure" },
                { "dosbox_svn_ce", "DOSBox-SVN CE" },
                { "dosbox_svn", "DOSBox-SVN" },
                { "DoubleCherryGB", "DoubleCherryGB" },
                { "doukutsu_rs", "d-rs" },
                { "duckstation", "DuckStation" },
                { "easyrpg", "EasyRPG Player" },
                { "ecwolf", "ecwolf" },
                { "emuscv", "Libretro-EmuSCV" },
                { "emux_chip8", "Emux CHIP-8" },
                { "emux_gb", "Emux GB" },
                { "emux_nes", "Emux NES" },
                { "emux_sms", "Emux SMS" },
                { "ep128emu_core", "ep128emu" },
                { "fake08", "fake-08" },
                { "fbalpha2012_cps1", "FB Alpha 2012 CPS-1" },
                { "fbalpha2012_cps2", "FB Alpha 2012 CPS-2" },
                { "fbalpha2012_cps3", "FB Alpha 2012 CPS-3" },
                { "fbalpha2012", "FB Alpha 2012" },
                { "fbalpha2012_neogeo", "FB Alpha 2012 Neo Geo" },
                { "fbalpha", "FB Alpha" },
                { "fbneo", "FinalBurn Neo" },
                { "fceumm", "FCEUmm" },
                { "ffmpeg", "FFmpeg" },
                { "fixgb", "fixGB" },
                { "fixnes", "fixNES" },
                { "flycast_gles2", "Flycast GLES2" },
                { "flycast", "Flycast" },
                { "fmsx", "fMSX" },
                { "freechaf", "FreeChaF" },
                { "freeintv", "freeintv" },
                { "freej2me", "FreeJ2ME-Plus" },
                { "frodo", "Frodo" },
                { "fsuae", "FS-UAE" },
                { "fuse", "Fuse" },
                { "gambatte", "Gambatte" },
                { "gearboy", "Gearboy" },
                { "gearcoleco", "Gearcoleco" },
                { "geargrafx", "Geargrafx" },
                { "gearlynx", "Gearlynx" },
                { "gearsystem", "Gearsystem" },
                { "geartowns", "Geartowns" },
                { "genesis_plus_gx", "Genesis Plus GX" },
                { "genesis_plus_gx_expanded", "Genesis Plus GX" },
                { "genesis_plus_gx_wide", "Genesis Plus GX Wide" },
                { "geolith", "Geolith" },
                { "gme", "Game Music Emu" },
                { "gong", "gong" },
                { "gpsp", "gpSP" },
                { "gw", "Game & Watch" },
                { "handy", "Handy" },
                { "hatari", "Hatari" },
                { "hatari2014", "Hatari2014" },
                { "hatarib", "hatariB" },
                { "hbmame", "HBMAME (Git)" },
                { "higan_sfc_balanced", "nSide (Super Famicom Balanced)" },
                { "higan_sfc", "nSide (Super Famicom Accuracy)" },
                { "holani", "holani" },
                { "imageviewer", "image display" },
                { "ishiiruka", "Ishiiruka" },
                { "jaxe", "JAXE" },
                { "jollycv", "Jollycv" },
                { "jumpnbump", "jumpnbump" },
                { "kronos", "Kronos" },
                { "lowresnx", "LowRes NX" },
                { "lutro", "lutro" },
                { "m2000", "M2000" },
                { "mame2000", "MAME 2000" },
                { "mame2003", "MAME 2003 (0.78)" },
                { "mame2003_midway", "MAME 2003 Midway" },
                { "mame2003_plus", "MAME 2003-Plus" },
                { "mame2009", "MAME 2009 (0.135u4)" },
                { "mame2010", "MAME 2010" },
                { "mame2014", "MAME 2014" },
                { "mame2015", "MAME 2015 (0.160)" },
                { "mame2016", "MAME 2016" },
                { "mamearcade", "MAME (Git)" },
                { "mame", "MAME" },
                { "mednafen_gba", "Beetle GBA" },
                { "mednafen_lynx", "Beetle Lynx" },
                { "mednafen_ngp", "Beetle NeoPop" },
                { "mednafen_pce_fast", "Beetle PCE Fast" },
                { "mednafen_pce", "Beetle PCE" },
                { "mednafen_pcfx", "Beetle PC-FX" },
                { "mednafen_psx_hw", "Beetle PSX HW" },
                { "mednafen_psx", "Beetle PSX" },
                { "mednafen_saturn", "Beetle Saturn" },
                { "mednafen_snes", "Mednafen bSNES" },
                { "mednafen_supafaust", "Beetle Supafaust" },
                { "mednafen_supergrafx", "Beetle SuperGrafx" },
                { "mednafen_vb", "Beetle VB" },
                { "mednafen_wswan", "Beetle WonderSwan" },
                { "melonds", "melonDS" },
                { "melondsds", "melonDS DS" },
                { "melondsds_splitscreen", "melonDS DS Splitscreen" },
                { "mesen-s", "Mesen-S" },
                { "mesen", "Mesen" },
                { "mess2015", "MESS 2015 (0.160)" },
                { "meteor", "Meteor" },
                { "mgba", "mGBA" },
                { "mgba_splitscreen", "mGBA Splitscreen" },
                { "minivmac", "MinivmacII" },
                { "moonlight", "Moonlight" },
                { "mpv", "MPV" },
                { "mrboom", "Mr.Boom" },
                { "mupen64plus_next_develop", "Mupen64Plus-Next" },
                { "mupen64plus_next_gles2", "Mupen64Plus-Next" },
                { "mupen64plus_next_gles3", "Mupen64Plus-Next" },
                { "mupen64plus_next", "Mupen64Plus-Next" },
                { "mu", "Mu" },
                { "nekop2", "Neko Project II" },
                { "neocd", "NeoCD" },
                { "nestopia", "Nestopia" },
                { "noods", "NooDS" },
                { "np2kai", "Neko Project II kai" },
                { "nxengine", "NXEngine" },
                { "o2em", "O2EM" },
                { "oberon", "Oberon" },
                { "open-source-notices", "" },
                { "openlara", "OpenLara" },
                { "opentyrian", "OpenTyrian" },
                { "opera", "Opera" },
                { "parallel_n64_debug", "ParaLLEl (Debug)" },
                { "parallel_n64", "ParaLLEl N64" },
                { "pascal_pong", "PascalPong" },
                { "pcem", "PCem" },
                { "pcsx1", "PCSX1" },
                { "pcsx2", "LRPS2" },
                { "pcsx_rearmed_interpreter", "PCSX ReARMed [Interpreter]" },
                { "pcsx_rearmed", "PCSX-ReARMed" },
                { "pcsx_rearmed_neon", "PCSX ReARMed [NEON]" },
                { "pd777", "Pd777" },
                { "picodrive", "PicoDrive" },
                { "play", "Play!" },
                { "playdiaemu", "PlaydiaEmu" },
                { "pocketcdg", "pocketcdg" },
                { "pokemini", "PokeMini" },
                { "pom2", "POM2" },
                { "potator", "Potator" },
                { "ppsspp", "PPSSPP" },
                { "prboom", "PrBoom" },
                { "prosystem", "ProSystem" },
                { "puae2021", "PUAE 2021" },
                { "puae", "PUAE" },
                { "px68k", "PX68K" },
                { "quasi88", "QUASI88" },
                { "quicknes", "QuickNES" },
                { "race", "RACE" },
                { "redbook", "Redbook" },
                { "reminiscence", "REminiscence" },
                { "remotejoy", "RemoteJoy" },
                { "retro8", "retro-8 (alpha)" },
                { "retrodream", "RetroDream" },
                { "rustation", "Rustation" },
                { "sameboy", "SameBoy" },
                { "sameduck", "SameDuck" },
                { "same_cdi", "SAME_CDI" },
                { "scummvm", "ScummVM" },
                { "simcp", "SimCoupe" },
                { "sm2", "SM2-Emu" },
                { "smsplus", "SMS Plus GX" },
                { "snes9x2002", "Snes9x 2002" },
                { "snes9x2005", "Snes9x 2005" },
                { "snes9x2005_plus", "Snes9x 2005 Plus" },
                { "snes9x2010", "Snes9x 2010" },
                { "snes9x", "Snes9x" },
                { "squirreljme", "SquirrelJME" },
                { "stella2014", "Stella 2014" },
                { "stella", "Stella" },
                { "stonesoup", "Dungeon Crawl Stone Soup" },
                { "superbroswar", "Super Bros War" },
                { "supermodel", "Supermodel" },
                { "swanstation", "SwanStation" },
                { "tempgba", "TempGBA" },
                { "testaudio_callback", "TestAudio Callback" },
                { "testaudio_no_callback", "TestAudio NoCallback" },
                { "testaudio_playback_wav", "TestAudio Playback Wav" },
                { "testgl_compute_shaders", "TestGL ComputeShaders" },
                { "testgl_ff", "TestGL (FF)" },
                { "testgl", "TestGL" },
                { "testinput_buttontest", "Button Test" },
                { "testretroluxury", "Test RetroLuxury" },
                { "testsw", "TestSW" },
                { "testsw_vram", "TestSW VRAM" },
                { "testvulkan_async_compute", "TestVulkan AsyncCompute" },
                { "testvulkan", "TestVulkan" },
                { "test", "Test" },
                { "test_netplay", "netplay-test" },
                { "tgbdual", "TGB Dual" },
                { "theodore", "theodore" },
                { "thepowdertoy", "ThePowderToy" },
                { "tic80", "TIC-80" },
                { "tyrquake", "TyrQuake" },
                { "uae4arm", "UAE4ARM" },
                { "ume2015", "UME 2015 (0.160)" },
                { "uzem", "Uzem" },
                { "v_bear", "Funtech Super A'Can" },
                { "vaporspec", "VaporSpec" },
                { "vbam", "VBA-M" },
                { "vba_next", "VBA Next" },
                { "vboycolor", "VBoy Color" },
                { "vecx", "VecX" },
                { "vemulator", "VeMUlator" },
                { "vice_x128", "VICE x128" },
                { "vice_x64sc", "VICE x64sc" },
                { "vice_x64", "VICE x64" },
                { "vice_xcbm2", "VICE xcbm2" },
                { "vice_xcbm5x0", "VICE xcbm5x0" },
                { "vice_xpet", "VICE xpet" },
                { "vice_xplus4", "VICE xplus4" },
                { "vice_xscpu64", "VICE xscpu64" },
                { "vice_xvic", "VICE xvic" },
                { "vircon32", "Vircon32" },
                { "virtualjaguar", "Virtual Jaguar" },
                { "vitaquake2-rogue", "vitaQuake 2 [Rogue]" },
                { "vitaquake2-xatrix", "vitaQuake 2 [Xatrix]" },
                { "vitaquake2-zaero", "vitaQuake 2 [Zaero]" },
                { "vitaquake2", "vitaQuakeII" },
                { "vitaquake3", "vitaQuake 3" },
                { "vitavoyager", "vitaVoyager" },
                { "wasm4", "WASM-4" },
                { "x1", "x1" },
                { "x64sdl", "VICE SDL" },
                { "xrick", "xrick" },
                { "yabasanshiro", "YabaSanshiro" },
                { "yabause", "Yabause" },
                { "ymir", "Emir" },
                { "zc255", "Zelda Classic 2.55 Prototype" },
                { "zcdi", "zcdi" },
                { "zesarpcw", "ZEsarPCW" },
            };

            if (coreNames.TryGetValue(core, out string ret))
                return ret;

            var sb = new StringBuilder(core.Replace("_", " "));

            bool space = true;

            for (int i = 0; i < sb.Length; i++)
            {
                sb[i] = space ? char.ToUpperInvariant(sb[i]) : char.ToLowerInvariant(sb[i]);
                space = (sb[i] == ' ');
            }

            return sb.ToString();
        }

        /// <summary>
        /// Configuration of core options in file retroarch-core-options.cfg.
        /// In some cases options can be changed in retroarch config or other files also.
        /// </summary>
        /// <param name="retroarchConfig"></param>
        /// <param name="system"></param>
        /// <param name="core"></param>
        private void ConfigureCoreOptions(ConfigFile retroarchConfig, string system, string core)
        {
            if (SystemConfig.isOptSet("game_specific_options") && SystemConfig.getOptBoolean("game_specific_options"))
            {
                string cleanCoreName = GetCoreName(core);
                string retroArchOptFileFolder = Path.Combine(AppConfig.GetFullPath("retroarch"), "config", cleanCoreName);
                string romName = Path.GetFileNameWithoutExtension(SystemConfig["rom"]);
                string contentFolder = Path.GetDirectoryName(SystemConfig["rom"]);
                string contentFolderName = contentFolder != null ? new DirectoryInfo(contentFolder).Name : "";

                try
                {
                    if (File.Exists(Path.Combine(retroArchOptFileFolder, romName + ".opt")) || File.Exists(Path.Combine(retroArchOptFileFolder, romName + ".cfg")))
                        SimpleLogger.Instance.Warning("[WARNING] A core cfg file exists for the game, RetroBat might not work correctly");
                    if (File.Exists(Path.Combine(retroArchOptFileFolder, contentFolder + ".opt")) || File.Exists(Path.Combine(retroArchOptFileFolder, contentFolder + ".cfg")))
                        SimpleLogger.Instance.Warning("[WARNING] A core cfg file exists for the content dir, RetroBat might not work correctly");
                    if (File.Exists(Path.Combine(retroArchOptFileFolder, cleanCoreName + ".opt")) || File.Exists(Path.Combine(retroArchOptFileFolder, cleanCoreName + ".cfg")))
                        SimpleLogger.Instance.Warning("[WARNING] A core cfg file exists for the core, RetroBat might not work correctly");
                }
                catch { }
            }

            InputRemap = new Dictionary<string, string>();

            // ratio is widescreen ?
            int idx = ratioIndexes.IndexOf(SystemConfig["ratio"]);
            if (idx == 1 || idx == 2 || idx == 4 || idx == 6 || idx == 7 || idx == 9 || idx == 14 || idx == 16 || idx == 18 || idx == 19 || idx == 24)
                _isWidescreen = true;

            var coreSettings = ConfigFile.FromFile(Path.Combine(RetroarchPath, "retroarch-core-options.cfg"), new ConfigFileOptions() { CaseSensitive = true });
            SimpleLogger.Instance.Info("[INFO] Configuring core options in retroarch-core-options file.");

            Configure4Do(retroarchConfig, coreSettings, system, core);
            Configure81(retroarchConfig, coreSettings, system, core);
            Configurea5200(retroarchConfig, coreSettings, system, core);
            ConfigureamiArcadia(retroarchConfig, coreSettings, system, core);
            Configureamiberry(retroarchConfig, coreSettings, system, core);
            ConfigureAnybor(retroarchConfig, coreSettings, system, core);
            ConfigureApplewin(retroarchConfig, coreSettings, system, core);
            ConfigureAtari800(retroarchConfig, coreSettings, system, core);
            ConfigureAzahar(retroarchConfig, coreSettings, system, core);
            ConfigureB2(retroarchConfig, coreSettings, system, core);
            ConfigureBennuGD(retroarchConfig, coreSettings, system, core);
            ConfigureBK(retroarchConfig, coreSettings, system, core);
            ConfigureBoom3(retroarchConfig, coreSettings, system, core);
            ConfigureBlueMsx(retroarchConfig, coreSettings, system, core);
            Configurebsnes(retroarchConfig, coreSettings, system, core);
            Configurebsnesjg(retroarchConfig, coreSettings, system, core);
            ConfigureCannonball(retroarchConfig, coreSettings, system, core);
            ConfigureCap32(retroarchConfig, coreSettings, system, core);
            ConfigureCemu(retroarchConfig, coreSettings, system, core);
            ConfigureCitra(retroarchConfig, coreSettings, system, core);
            ConfigureCraft(retroarchConfig, coreSettings, system, core);
            ConfigureCrocoDS(retroarchConfig, coreSettings, system, core);
            ConfigureDice(retroarchConfig, coreSettings, system, core);
            ConfigureDesmume(retroarchConfig, coreSettings, system, core);
            ConfigureDolphin(retroarchConfig, coreSettings, system, core);
            ConfigureDosboxPure(retroarchConfig, coreSettings, system, core);
            ConfigureDoublecherrygb(retroarchConfig, coreSettings, system, core);
            ConfigureDRS(retroarchConfig, coreSettings, system, core);
            ConfigureeasyRPG(retroarchConfig, coreSettings, system, core);
            Configureecwolf(retroarchConfig, coreSettings, system, core);
            ConfigureEmuscv(retroarchConfig, coreSettings, system, core);
            ConfigureEp128(retroarchConfig, coreSettings, system, core);
            ConfigureFake08(retroarchConfig, coreSettings, system, core);
            ConfigureFbalpha(retroarchConfig, coreSettings, system, core);
            ConfigureFbalpha2012(retroarchConfig, coreSettings, system, core);
            ConfigureFbalpha2012Neogeo(retroarchConfig, coreSettings, system, core);
            ConfigureFbalphaCPS1(retroarchConfig, coreSettings, system, core);
            ConfigureFbalphaCPS2(retroarchConfig, coreSettings, system, core);
            ConfigureFbalphaCPS3(retroarchConfig, coreSettings, system, core);
            ConfigureFbneo(retroarchConfig, coreSettings, system, core);
            ConfigureFCEumm(retroarchConfig, coreSettings, system, core);
            ConfigureFlycast(retroarchConfig, coreSettings, system, core);
            ConfigureFreej2me(retroarchConfig, coreSettings, system, core);
            ConfigureFrodo(retroarchConfig, coreSettings, system, core);
            ConfigureFuse(retroarchConfig, coreSettings, system, core);
            ConfigureGambatte(retroarchConfig, coreSettings, system, core);
            ConfigureGearboy(retroarchConfig, coreSettings, system, core);
            ConfigureGearColeco(retroarchConfig, coreSettings, system, core);
            ConfigureGearGrafx(retroarchConfig, coreSettings, system, core);
            ConfigureGearlynx(retroarchConfig, coreSettings, system, core);
            ConfigureGearSystem(retroarchConfig, coreSettings, system, core);
            ConfigureGearTowns(retroarchConfig, coreSettings, system, core);
            ConfigureGenesisPlusGX(retroarchConfig, coreSettings, system, core);
            ConfigureGenesisPlusGXWide(retroarchConfig, coreSettings, system, core);
            ConfigureGeolith(retroarchConfig, coreSettings, system, core);
            ConfigureGong(retroarchConfig, coreSettings, system, core);
            Configuregpsp(retroarchConfig, coreSettings, system, core);
            ConfigureHandy(retroarchConfig, coreSettings, system, core);
            ConfigureHatari2014(retroarchConfig, coreSettings, system, core);
            ConfigureHatariB(retroarchConfig, coreSettings, system, core);
            ConfigureJollyCV(retroarchConfig, coreSettings, system, core);
            ConfigureKronos(retroarchConfig, coreSettings, system, core);
            ConfigureLRPS2(retroarchConfig, coreSettings, system, core);
            ConfigureM2000(retroarchConfig, coreSettings, system, core);
            ConfigureMame(retroarchConfig, coreSettings, system, core);
            ConfigureMame2000(retroarchConfig, coreSettings, system, core);
            ConfigureMame2003(retroarchConfig, coreSettings, system, core);
            ConfigureMame2003Plus(retroarchConfig, coreSettings, system, core);
            ConfigureMame2010(retroarchConfig, coreSettings, system, core);
            ConfigureMame2014(retroarchConfig, coreSettings, system, core);
            ConfigureMame2016(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenLynx(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenNgp(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenPce(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenPceFast(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenPCFX(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenPsxHW(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenPsx(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenSaturn(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenSuperGrafx(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenVB(retroarchConfig, coreSettings, system, core);
            ConfigureMednafenWswan(retroarchConfig, coreSettings, system, core);
            ConfigureMesen(retroarchConfig, coreSettings, system, core);
            ConfigureMesenS(retroarchConfig, coreSettings, system, core);
            ConfigureMupen64(retroarchConfig, coreSettings, system, core);
            ConfigureMelonDS(retroarchConfig, coreSettings, system, core);
            ConfigureMelonDSds(retroarchConfig, coreSettings, system, core);
            ConfigureMelonDSdsSplitscreen(retroarchConfig, coreSettings, system, core);
            ConfiguremGBA(retroarchConfig, coreSettings, system, core);
            ConfiguremGBASplit(retroarchConfig, coreSettings, system, core);
            ConfigureMrBoom(retroarchConfig, coreSettings, system, core);
            ConfigureNeocd(retroarchConfig, coreSettings, system, core);
            ConfigureNestopia(retroarchConfig, coreSettings, system, core);
            ConfigureNoods(retroarchConfig, coreSettings, system, core);
            ConfigureNp2kai(retroarchConfig, coreSettings, system, core);
            ConfigureO2em(retroarchConfig, coreSettings, system, core);
            ConfigureOpenLara(retroarchConfig, coreSettings, system, core);
            ConfigureOpera(retroarchConfig, coreSettings, system, core);
            ConfigureParallelN64(retroarchConfig, coreSettings, system, core);
            ConfigurePcsxRearmed(retroarchConfig, coreSettings, system, core);
            ConfigurePd777(retroarchConfig, coreSettings, system, core);
            ConfigurePicodrive(retroarchConfig, coreSettings, system, core);
            ConfigurePlaydiaEmu(retroarchConfig, coreSettings, system, core);
            ConfigurePocketCDG(retroarchConfig, coreSettings, system, core);
            ConfigurePokeMini(retroarchConfig, coreSettings, system, core);
            ConfigurePom2(retroarchConfig, coreSettings, system, core);
            ConfigurePotator(retroarchConfig, coreSettings, system, core);
            ConfigurePpsspp(retroarchConfig, coreSettings, system, core);
            ConfigurePrBoom(retroarchConfig, coreSettings, system, core);
            ConfigureProSystem(retroarchConfig, coreSettings, system, core);
            ConfigurePuae(retroarchConfig, coreSettings, system, core);
            ConfigurePX68k(retroarchConfig, coreSettings, system, core);
            ConfigureQuasi88(retroarchConfig, coreSettings, system, core);
            ConfigureRace(retroarchConfig, coreSettings, system, core);
            ConfigureRetro8(retroarchConfig, coreSettings, system, core);
            ConfigureSameBoy(retroarchConfig, coreSettings, system, core);
            ConfigureSameCDI(retroarchConfig, coreSettings, system, core);
            ConfigureSameDuck(retroarchConfig, coreSettings, system, core);
            ConfigureScummVM(retroarchConfig, coreSettings, system, core);
            ConfigureSm2(retroarchConfig, coreSettings, system, core);
            ConfigureSNes9x(retroarchConfig, coreSettings, system, core);
            ConfigureSNes9x2005(retroarchConfig, coreSettings, system, core);
            ConfigureStella(retroarchConfig, coreSettings, system, core);
            ConfigureStella2014(retroarchConfig, coreSettings, system, core);
            ConfigureSupermodel(retroarchConfig, coreSettings, system, core);
            ConfigureSwanStation(retroarchConfig, coreSettings, system, core);
            ConfigureTGBDual(retroarchConfig, coreSettings, system, core);
            ConfigureTheodore(retroarchConfig, coreSettings, system, core);
            ConfigureTyrquake(retroarchConfig, coreSettings, system, core);
            ConfigureVBoyColor(retroarchConfig, coreSettings, system, core);
            ConfigureVecx(retroarchConfig, coreSettings, system, core);
            Configurevice(retroarchConfig, coreSettings, system, core);
            ConfigureVirtualJaguar(retroarchConfig, coreSettings, system, core);
            ConfigureVitaquake2 (retroarchConfig, coreSettings, system, core);
            Configurex1(retroarchConfig, coreSettings, system, core);
            ConfigureYabause(retroarchConfig, coreSettings, system, core);
            ConfigureYabasanshiro(retroarchConfig, coreSettings, system, core);
            ConfigureYmir(retroarchConfig, coreSettings, system, core);
            ConfigureZc255(retroarchConfig, coreSettings, system, core);
            ConfigureZcdi(retroarchConfig, coreSettings, system, core);
            ConfigureZEsarPCW(retroarchConfig, coreSettings, system, core);

            if (coreSettings.IsDirty)
                coreSettings.Save(Path.Combine(RetroarchPath, "retroarch-core-options.cfg"), true);

            // Disable Bezel as default if a widescreen ratio is set. Can be manually set.
            if (SystemConfig.isOptSet("ratio") && !SystemConfig.isOptSet("bezel"))
            {
                if (_isWidescreen)
                {
                    retroarchConfig["aspect_ratio_index"] = idx.ToString();
                    retroarchConfig["video_aspect_ratio_auto"] = "false";
                    SystemConfig["bezel"] = "none";
                }
            }

            // Inject custom input_libretro_device_pXX values into remap file, as it's no longer supported in retroarch.cfg file
            SimpleLogger.Instance.Info("[INFO] Configuring Input Remap file in retroarch\\config\\remaps\\" + GetCoreName(core));

            bool mameAuto = coreSettings["mame_buttons_profiles"] == "enabled"; // If user selected mame autoconfig: no specific treatment for MAME
            if (mameAuto)
                SimpleLogger.Instance.Info("[INFO] User selected libretro mame game configuration option, disabling RetroBat layout mapping.");

            if (InputRemap != null && InputRemap.Count == 0)
            {
                for (int i = 1; i <= 8; i++)
                {
                    var dev = retroarchConfig["input_libretro_device_p" + i];
                    if (string.IsNullOrEmpty(dev))
                        continue;

                    InputRemap["input_libretro_device_p" + i] = dev;

                    var mode = retroarchConfig["input_player" + i + "_analog_dpad_mode"];
                    if (!string.IsNullOrEmpty(mode))
                        InputRemap["input_player" + i + "_analog_dpad_mode"] = mode;

                    var index = i - 1;
                    InputRemap["input_remap_port_p" + i] = index.ToString();
                }

                // Turbo section
                InputRemap["input_turbo_allow_dpad"] = retroarchConfig["input_turbo_allow_dpad"];
                InputRemap["input_turbo_bind"] = retroarchConfig["input_turbo_bind"];
                InputRemap["input_turbo_button"] = retroarchConfig["input_turbo_button"];
                InputRemap["input_turbo_duty_cycle"] = retroarchConfig["input_turbo_duty_cycle"];
                InputRemap["input_turbo_enable"] = retroarchConfig["input_turbo_enable"];
                InputRemap["input_turbo_mode"] = retroarchConfig["input_turbo_mode"];
                InputRemap["input_turbo_period"] = retroarchConfig["input_turbo_period"];

                GenerateCoreInputRemap(system, core, InputRemap, coreSettings, mameAuto);
            }

            // Injects cores input remaps
            if (InputRemap.Count > 0)
            {
                CreateInputRemap(GetCoreName(core), cfg =>
                {
                    foreach (var remap in InputRemap)
                        cfg[remap.Key] = remap.Value;
                });
            }
            else
                DeleteInputRemap(GetCoreName(core));

            // Specific treatment for MAME as RetroArch reads data from MAME.opt and not from global settings
            if (core == "mame")
            {
                string mameOptFileFolder = Path.Combine(AppConfig.GetFullPath("retroarch"), "config", "MAME");
                if (!Directory.Exists(mameOptFileFolder))
                    try { Directory.CreateDirectory(mameOptFileFolder); } catch { }

                string mameOptFile = Path.Combine(mameOptFileFolder, "MAME.opt");
                if (!File.Exists(mameOptFile))
                    try { File.Create(mameOptFile).Close(); } catch { }

                var mameCoreSettings = ConfigFile.FromFile(mameOptFile, new ConfigFileOptions() { CaseSensitive = true });

                foreach (var setting in coreSettings)
                {
                    if (setting.Name.StartsWith("mame_") && !setting.Name.Contains("_current"))
                    {
                        mameCoreSettings[setting.Name] = setting.Value;
                    }
                }

                mameCoreSettings.Save(mameOptFile, true);
            }
        }

        #region Core configuration
        private void Configure4Do(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "4do")
                return;

            BindBoolFeatureOn(coreSettings, "4do_high_resolution", "high_resolution", "enabled", "disabled");
            BindFeature(coreSettings, "4do_cpu_overclock", "cpu_overclock", "1.0x (12.50Mhz)");
            BindFeature(coreSettings, "4do_bios", "4do_bios", "Panasonic FZ-1");
            BindFeature(coreSettings, "4do_region", "4do_region", "ntsc");

            // Game hacks
            string rom = SystemConfig["rom"].AsIndexedRomName();
            foreach (var hackName in operaHacks.Select(h => h.Value).Distinct())
                coreSettings["4do_" + hackName] = operaHacks.Any(h => h.Value == hackName && rom.Contains(h.Key)) ? "enabled" : "disabled";

            // If ROM includes the word 'Disc', assume it's a multi disc game, and enable shared nvram if the option isn't set.
            if (Features.IsSupported("4do_nvram_storage"))
            {
                if (SystemConfig.isOptSet("nvram_storage"))
                    coreSettings["4do_nvram_storage"] = SystemConfig["nvram_storage"];
                else if (!string.IsNullOrEmpty(SystemConfig["rom"]) && SystemConfig["rom"].ToLower().Contains("disc"))
                    coreSettings["4do_nvram_storage"] = "shared";
                else
                    coreSettings["4do_nvram_storage"] = "per game";
            }

            // Controls
            BindFeature(coreSettings, "4do_active_devices", "active_devices", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "4do_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "4do_controller2", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p3", "4do_controller3", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p4", "4do_controller4", "1");
            if (SystemConfig["4do_controller2"] == "2")
                retroarchConfig["input_player2_mouse_index"] = "0";

            // Lightgun
            SetupLightGuns(retroarchConfig, "260", core);
        }

        private void Configure81(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "81")
                return;

            BindBoolFeatureOn(coreSettings, "81_fast_load", "81_fast_load", "enabled", "disabled");
            BindBoolFeatureAuto(coreSettings, "81_highres", "81_highres", "WRX", "none", "auto");
            BindBoolFeatureAuto(coreSettings, "81_chroma_81", "81_chroma_81", "enabled", "disabled", "auto");
            BindFeature(coreSettings, "81_video_presets", "81_video_presets", "clean");
            BindFeature(coreSettings, "81_sound", "81_sound", "auto");

            // Controls
            BindFeature(retroarchConfig, "input_libretro_device_p1", "zx81_controller1", "257");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "zx81_controller2", "259");
        }

        private void Configurea5200(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "a5200")
                return;

            BindFeature(coreSettings, "a5200_mix_frames", "a5200_mix_frames", "disabled");

            // Audio Filter
            if (Features.IsSupported("a5200_low_pass_filter"))
            {
                if (SystemConfig.isOptSet("a5200_low_pass_filter") && SystemConfig["a5200_low_pass_filter"].ToIntegerString() != "0")
                {
                    coreSettings["a5200_low_pass_filter"] = "enabled";
                    coreSettings["a5200_low_pass_range"] = SystemConfig["a5200_low_pass_filter"].ToIntegerString();
                }
                else
                {
                    coreSettings["a5200_low_pass_filter"] = "disabled";
                    coreSettings["a5200_low_pass_range"] = "60";
                }
            }

            // Controls
            BindFeature(coreSettings, "a5200_input_hack", "a5200_input_hack", "disabled");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "a5200_controller1", "1");
        }

        private void ConfigureamiArcadia(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "amiarcadia")
                return;

            BindBoolFeatureOn(coreSettings, "amiarcadia_demultiplex", "amiarcadia_demultiplex", "enabled", "disabled");
            BindFeature(coreSettings, "amiarcadia_machine", "amiarcadia_machine", system == "arcadia" ? "Arcadia" : "Interton");
            BindFeature(coreSettings, "amiarcadia_region", "amiarcadia_region", "PAL");
        }

        /// <summary>
        /// The libretro core scans a single directory for Kickstart ROMs. It picks that directory
        /// from a fixed priority list (libretro.cpp, core_entry) where the frontend save directory
        /// comes before the frontend system directory, and it creates an empty "Kickstarts" folder
        /// there on every WHDLoad launch. That empty folder then wins the list and hides
        /// \bios\amiberry, so the WHDBooter can no longer resolve the Kickstart a game asks for.
        /// Mirroring the available ROMs there keeps the winning folder a populated one.
        /// </summary>
        private void ConfigureAmiberryWhdKickstarts(string system)
        {
            if (string.IsNullOrEmpty(system))
                return;

            string savesPath = AppConfig.GetFullPath("saves");
            string biosPath = AppConfig.GetFullPath("bios");

            if (string.IsNullOrEmpty(savesPath) || string.IsNullOrEmpty(biosPath))
                return;

            // Must stay aligned with the save path built in LibRetro.Generator.Configure()
            string targetPath = Path.Combine(savesPath, system, "LR-amiberry", "Kickstarts");

            // Core specific bios folder first, then the shared one
            var sourcePaths = new List<string>
            {
                Path.Combine(biosPath, "amiberry"),
                biosPath
            };

            // The WHDBooter can request a Kickstart other than the one of the selected model,
            // so every known file is mirrored, not only the ones of the current family.
            var fileNames = new List<string>();

            foreach (var entry in _amiberryKickstarts)
                fileNames.AddRange(entry.Value);

            foreach (var entry in _amiberryKickstartsExt)
                fileNames.AddRange(entry.Value);

            // Needed by load_keyring() for encrypted (Cloanto) ROMs
            fileNames.Add("rom.key");

            int available = 0;

            foreach (var fileName in fileNames.Distinct(StringComparer.InvariantCultureIgnoreCase))
            {
                string target = Path.Combine(targetPath, fileName);

                if (File.Exists(target))
                {
                    available++;
                    continue;
                }

                string source = sourcePaths.Select(p => Path.Combine(p, fileName)).FirstOrDefault(File.Exists);

                if (source == null)
                    continue;

                try
                {
                    FileTools.TryCreateDirectory(targetPath);
                    File.Copy(source, target, false);
                    available++;
                    SimpleLogger.Instance.Info("[Amiberry] Mirrored Kickstart into the ROM scan path: " + fileName);
                }
                catch (Exception ex)
                {
                    SimpleLogger.Instance.Error("[Amiberry] Failed to mirror Kickstart " + fileName + " - " + ex.Message);
                }
            }

            if (available > 0)
            {
                SimpleLogger.Instance.Info("[Amiberry] ROM scan path: " + targetPath + " (" + available + " file(s))");
                return;
            }

            // Nothing could be mirrored. Remove the folder if the core created it empty on an
            // earlier run, so the priority list falls through to \bios\amiberry instead.
            try
            {
                if (Directory.Exists(targetPath) && !Directory.EnumerateFileSystemEntries(targetPath).Any())
                {
                    Directory.Delete(targetPath);
                    SimpleLogger.Instance.Info("[Amiberry] Removed the empty Kickstarts folder so \\bios\\amiberry is used for the ROM scan.");
                }
            }
            catch { }
        }

        private void Configureamiberry(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "amiberry")
                return;

            // System
            string defaultModel = "A500";
            switch (system)
            {
                case "amiga1200": defaultModel = "A1200"; break;
                case "amiga4000": defaultModel = "A4040"; break;
                case "amigacd32": defaultModel = "CD32"; break;
                case "amigacdtv": defaultModel = "CDTV"; break;
                case "amiga600": defaultModel = "A600"; break;
            }

            BindFeature(coreSettings, "amiberry_model", "amiberry_model", defaultModel);
            BindFeature(coreSettings, "amiberry_cpu_model", "amiberry_cpu_model", "auto");

            // Kickstart
            string selectedModel = SystemConfig.isOptSet("amiberry_model") && !string.IsNullOrEmpty(SystemConfig["amiberry_model"]) ? SystemConfig["amiberry_model"] : defaultModel;

            ConfigureAmiberryKickstart(coreSettings, selectedModel);
            ConfigureCDSystemsExtRoms(selectedModel);
            ConfigureAmiberryWhdKickstarts(system);

            BindFeature(coreSettings, "amiberry_chipset", "amiberry_chipset", "auto");
            BindFeature(coreSettings, "amiberry_chipset_aga", "amiberry_chipset_aga", "auto");

            BindFeature(coreSettings, "amiberry_video_standard", "amiberry_video_standard", "auto");
            BindFeature(coreSettings, "amiberry_floppy_speed", "amiberry_floppy_speed", "100");

            // Video
            BindFeature(coreSettings, "amiberry_crop_overscan", "amiberry_crop_overscan", "disabled");
            BindFeature(coreSettings, "amiberry_internal_vsync", "amiberry_internal_vsync", "disabled");
            BindBoolFeature(coreSettings, "amiberry_statusline", "amiberry_statusline", "enabled", "disabled");
            BindFeature(coreSettings, "amiberry_statusline_size", "amiberry_statusline_size", "1x");
            BindBoolFeature(coreSettings, "amiberry_on_screen_keyboard", "amiberry_on_screen_keyboard", "enabled", "disabled");

            // Audio
            BindFeature(coreSettings, "amiberry_audio_rate", "amiberry_audio_rate", "auto");
            BindFeature(coreSettings, "amiberry_audio_interpolation", "amiberry_audio_interpolation", "auto");
            BindFeature(coreSettings, "amiberry_sound_filter", "amiberry_sound_filter", "off");
            BindFeature(coreSettings, "amiberry_stereo_separation", "amiberry_stereo_separation", "7");
            BindFeature(coreSettings, "amiberry_midi_output", "amiberry_midi_output", "disabled");

            // Controls
            if (system == "amigacd32")
            {
                coreSettings["amiberry_port0_device"] = "joystick";
                coreSettings["amiberry_port1_device"] = "joystick";
            }
            else
            {
                BindFeature(coreSettings, "amiberry_port0_device", "amiberry_port0_device", "mouse");
                BindFeature(coreSettings, "amiberry_port1_device", "amiberry_port1_device", "joystick");
            }

            BindBoolFeature(coreSettings, "amiberry_swap_ports", "amiberry_swap_ports", "enabled", "disabled");
            BindFeature(coreSettings, "amiberry_joyport_order", "amiberry_joyport_order", "auto");
            BindBoolFeatureOn(coreSettings, "amiberry_analog", "amiberry_analog", "enabled", "disabled");
            BindFeature(coreSettings, "amiberry_joy_deadzone", "amiberry_joy_deadzone", "33");
            BindFeature(coreSettings, "amiberry_analog_sensitivity", "amiberry_analog_sensitivity", "18");
            BindFeature(coreSettings, "amiberry_joy_as_mouse", "amiberry_joy_as_mouse", "disabled");

            string defaultDevice = system == "amigacd32" ? "513" : "769";
            BindFeature(retroarchConfig, "input_libretro_device_p1", "amiberry_controller1", defaultDevice);
            BindFeature(retroarchConfig, "input_libretro_device_p2", "amiberry_controller2", defaultDevice);

            BindBoolFeature(coreSettings, "amiberry_input_log", "amiberry_input_log", "enabled", "disabled");
        }

        /// <summary>
        /// Core profile for a "[XXXX]" build tag, read from system\tools\anybor_profiles.txt (profiles of the shipped core, one per line).
        /// Exact build first, then its variants (-dev, -mod...). Null = Auto.
        /// </summary>
        private string GetAnyborProfile(string build)
        {
            string file = Path.Combine(AppConfig.GetFullPath("retrobat"), "system", "tools", "anybor_profiles.txt");
            if (!File.Exists(file))
                return null;

            var matches = File.ReadAllLines(file)
                .Select(line => line.Trim())
                .Where(line => !line.StartsWith("#") && Regex.IsMatch(line, @"^v[\d.]+ " + build + @"(-|$)"))
                .ToList();

            return matches.FirstOrDefault(p => p.EndsWith(" " + build)) ?? matches.FirstOrDefault();
        }

        // Core engine range options (anybor_engine_<range>), each one lists the profiles of its builds
        static readonly string[] anyborEngineRanges = new string[] { "3000_3499", "3500_3749", "3750_3999", "4000_4999", "5000_plus" };

        private static string GetAnyborEngineRange(int build)
        {
            if (build < 3500) return "3000_3499";
            if (build < 3750) return "3500_3749";
            if (build < 4000) return "3750_3999";
            if (build < 5000) return "4000_4999";
            return "5000_plus";
        }

        private void ConfigureAnybor(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "anybor")
                return;

            // Engine build: ES option first, then the "[XXXX]" build tag used by the OpenBOR standalone, then the core auto detection
            string engine = "Auto";
            if (SystemConfig.isOptSet("anybor_engine") && !string.IsNullOrEmpty(SystemConfig["anybor_engine"]))
                engine = SystemConfig["anybor_engine"];
            else if (!string.IsNullOrEmpty(SystemConfig["rom"]))
            {
                // The core only reads "Build XXXX" file name tags: translate the RetroBat tag when the core has this exact build
                var tags = Regex.Matches(SystemConfig["rom"], @"\[(\d{4})\]");
                if (tags.Count > 0)
                {
                    string build = tags[tags.Count - 1].Groups[1].Value;
                    string profile = GetAnyborProfile(build);

                    if (profile != null)
                    {
                        engine = profile;
                        SimpleLogger.Instance.Info("[INFO] anybor: build tag [" + build + "] found, using engine " + profile);
                    }
                    else
                        SimpleLogger.Instance.Info("[INFO] anybor: no engine profile for build tag [" + build + "], using Auto");
                }
            }

            // anybor_engine On = core detection. Off = the profile set in its range option, the other ranges are cleared (the last set range wins)
            int engineBuild = engine == "Auto" ? 0 : Regex.Match(engine, @"\d{4}").Value.ToInteger();
            string engineRange = engineBuild > 0 ? GetAnyborEngineRange(engineBuild) : null;

            coreSettings["anybor_engine"] = engineRange != null ? "Off" : "On";
            foreach (string range in anyborEngineRanges)
                coreSettings["anybor_engine_" + range] = range == engineRange ? engine : "None";

            // CRT fitting : Auto follows RetroBat CRT screen output, vertical when the screen is rotated
            string switchRes = SystemConfig.GetValueOrDefault("retroarch.crt_switch_resolution", retroarchConfig["crt_switch_resolution"]);
            bool crtOutput = !string.IsNullOrEmpty(switchRes) && switchRes != "0";
            bool crtFraming = SystemConfig.isOptSet("anybor_crt_tv") && SystemConfig["anybor_crt_tv"] != "auto" ? SystemConfig.getOptBoolean("anybor_crt_tv") : crtOutput;
            string orientation = SystemConfig.GetValueOrDefault("retroarch.screen_orientation", retroarchConfig["screen_orientation"]);
            bool portrait = crtFraming && (orientation == "1" || orientation == "3");

            coreSettings["anybor_crt_tv"] = crtFraming ? "On" : "Off";
            BindFeature(coreSettings, "anybor_os_screen_orientation", "anybor_os_screen_orientation", portrait ? "Vertical" : "Horizontal", true);
            BindFeature(coreSettings, "anybor_crt_oversize_canvas_width", "anybor_crt_oversize_canvas_width", "Keep Game Width");
            BindFeature(coreSettings, "anybor_crt_oversize_canvas_height", "anybor_crt_oversize_canvas_height", "480px");
            BindFeature(coreSettings, "anybor_image_rotation", "anybor_image_rotation", "None");
            BindBoolFeatureOn(coreSettings, "anybor_content_overrides", "anybor_content_overrides", "On", "Off");

            // Save states and log
            BindFeature(coreSettings, "anybor_state_content", "anybor_state_content", "Smart");
            BindBoolFeatureOn(coreSettings, "anybor_state_compression", "anybor_state_compression", "On", "Off");
            BindBoolFeature(coreSettings, "anybor_gamelog", "anybor_gamelog", "On", "Off");

            BindBoolFeatureOn(coreSettings, "anybor_analog", "anybor_analog", "On", "Off");
            BindBoolFeatureOn(coreSettings, "anybor_macros", "anybor_macros", "On", "Off");

            // Rumble follows the game's own setting unless forced on or off
            string rumble = "Game-Defined";
            if (SystemConfig.isOptSet("anybor_rumble") && SystemConfig["anybor_rumble"] != "auto")
                rumble = SystemConfig.getOptBoolean("anybor_rumble") ? "Enabled" : "Disabled";
            coreSettings["anybor_rumble"] = rumble;

            // DIP switches
            BindFeature(coreSettings, "anybor_system_type", "anybor_system_type", "Default");
            BindFeature(coreSettings, "anybor_coins_per_credit", "anybor_coins_per_credit", "1");
            BindBoolFeature(coreSettings, "anybor_allow_inserting_coins", "anybor_allow_inserting_coins", "On", "Off");
            BindFeature(coreSettings, "anybor_coin_slots", "anybor_coin_slots", "Game-Defined");
            BindBoolFeature(coreSettings, "anybor_unlock_all_secrets", "anybor_unlock_all_secrets", "On", "Off");
            BindFeature(coreSettings, "anybor_lives", "anybor_lives", "Game-Defined");
            BindFeature(coreSettings, "anybor_credits", "anybor_credits", "Game-Defined");
            BindFeature(coreSettings, "anybor_health", "anybor_health", "Game-Defined");
            BindFeature(coreSettings, "anybor_energy", "anybor_energy", "Game-Defined");
            BindFeature(coreSettings, "anybor_implacable_march", "anybor_implacable_march", "Game-Defined");
            BindFeature(coreSettings, "anybor_multihit_glitch", "anybor_multihit_glitch", "Game-Defined");
            BindFeature(coreSettings, "anybor_touch_of_death", "anybor_touch_of_death", "Game-Defined");

            // ZIP content, screenshots and engine logs
            BindFeature(coreSettings, "anybor_zip_content_loading_mode", "anybor_zip_content_loading_mode", "Read Stored ZIP Content In Place");
            BindBoolFeature(coreSettings, "anybor_screenshot_files", "anybor_screenshot_files", "On", "Off");
            BindBoolFeatureOn(coreSettings, "anybor_file_logging", "anybor_file_logging", "On", "Off");

            // Never leave a pending "delete saved data" request in the global core options file
            coreSettings["anybor_clear_local_data"] = "Off";
        }

        private void ConfigureApplewin(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "applewin")
                return;

            // System
            BindFeature(coreSettings, "applewin_machine", "applewin_machine", "Apple //e (enhanced)");
            BindFeature(coreSettings, "applewin_video_refresh_rate", "applewin_video_refresh_rate", "60Hz");

            // Expansion slots
            BindFeature(coreSettings, "applewin_slot3", "applewin_slot3", "Empty");
            BindFeature(coreSettings, "applewin_slot4", "applewin_slot4", "Mockingboard C");
            BindFeature(coreSettings, "applewin_slot5", "applewin_slot5", "Empty");
            BindFeature(coreSettings, "applewin_slot7", "applewin_slot7", "Hard Disk Controller");

            // Video
            BindFeature(coreSettings, "applewin_video_mode", "applewin_video_mode", "Color (RGB Card/Monitor)");
            BindFeature(coreSettings, "applewin_video_style", "applewin_video_style", "Half Scanlines");

            // Disk control
            BindFeature(coreSettings, "applewin_disk_control_drive", "applewin_disk_control_drive", "Drive 1");
            BindFeature(coreSettings, "applewin_playlist_start", "applewin_playlist_start", "First");
            BindBoolFeature(coreSettings, "applewin_floppy_multidrive", "applewin_floppy_multidrive", "enabled", "disabled");

            // Shared 'disk_write' option. The core option means the opposite : it asks for write
            // PROTECTION. With protection off the core copies the image into its save directory and
            // runs the game from that copy, so the romset is never modified either way
            string diskWrite = GetDiskWriteMode();
            coreSettings["applewin_floppy_write_protect"] = (diskWrite == "1" || diskWrite == "reset") ? "disabled" : "enabled";

            // The core's working copies in save directory, which LibRetro.Generator
            // sets to 'saves\<system>' for every core (except mame and amiberry).
            ResetDiskSaveFiles(Path.Combine(AppConfig.GetFullPath("saves"), system), SystemConfig["rom"]);

            // Input
            BindFeature(coreSettings, "applewin_keyboard_type", "applewin_keyboard_type", "ASCII");
            BindFeatureSlider(coreSettings, "applewin_mouse_speed", "applewin_mouse_speed", "1.00", 2);

            // Game port device, player 1 only : the core exposes no device list for port 2,
            BindFeature(retroarchConfig, "input_libretro_device_p1", "applewin_controller1", "1");
        }

        private static readonly Dictionary<string, string[]> _amiberryKickstarts = new Dictionary<string, string[]>(StringComparer.InvariantCultureIgnoreCase)
        {
            { "A500OG", new[] { "kick33180.A500", "kick33180.A500.rom", "amiga-os-120.rom", "kick12.rom",
                "Kickstart v1.2 rev 33.180 (1986)(Commodore)(A500-A2000)[!].rom" } },

            { "A500", new[] { "kick34005.A500", "kick34005.A500.rom", "amiga-os-130.rom", "kick13.rom",
                "Kickstart v1.3 rev 34.5 (1987)(Commodore)(A500-A1000-A2000-CDTV)[!].rom", "kick.rom" } },

            { "A500+", new[] { "kick37175.A500", "kick37175.A500.rom", "amiga-os-204.rom", "kick20.rom", "kick204.rom",
                "Kickstart v2.04 rev 37.175 (1991)(Commodore)(A500+)[!].rom" } },

            { "A600", new[] { "kick40063.A600", "kick40063.A600.rom", "amiga-os-310-a600.rom", "kick205.rom", "kick31.rom",
                "Kickstart v3.1 rev 40.63 (1993)(Commodore)(A500-A600-A2000)[!].rom" } },

            { "A1200", new[] { "kick40068.A1200", "kick40068.A1200.rom", "amiga-os-310-a1200.rom", "kick31.rom",
                "Kickstart v3.1 rev 40.68 (1993)(Commodore)(A1200)[!].rom", "kick.rom" } },

            { "A4000", new[] { "kick40068.A4000", "kick40068.A4000.rom", "amiga-os-310-a4000.rom", "kick31.rom",
                "Kickstart v3.1 rev 40.68 (1993)(Commodore)(A4000).rom", "kick.rom" } },

            { "CD32", new[] { "kick40060.CD32", "kick40060.CD32.rom", "cd32.rom", "amiga-os-310-cd32.rom",
                "Kickstart v3.1 rev 40.60 (1993)(Commodore)(CD32).rom" } },

            { "CDTV", new[] { "kick34005.A500", "kick34005.A500.rom", "cdtv.rom", "amiga-os-130.rom", "kick13.rom",
                "Kickstart v1.3 rev 34.5 (1987)(Commodore)(A500-A1000-A2000-CDTV)[!].rom" } },
        };

        private static readonly Dictionary<string, string[]> _amiberryKickstartsExt = new Dictionary<string, string[]>(StringComparer.InvariantCultureIgnoreCase)
        {
            { "CD32", new[] { "cd32ext.rom", "amiga-ext-310-cd32.rom", "CD32 Extended.ROM" } },

            { "CDTV", new[] { "cdtvext.rom", "CDTV Extended.ROM" } },
        };

        private static string AmiberryModelFamily(string model)
        {
            if (string.IsNullOrEmpty(model))
                return "A500";
            if (model.Equals("A500OG", StringComparison.InvariantCultureIgnoreCase)) return "A500OG";
            if (model.StartsWith("A1200", StringComparison.InvariantCultureIgnoreCase)) return "A1200";
            if (model.StartsWith("A500+", StringComparison.InvariantCultureIgnoreCase)) return "A500+";
            if (model.StartsWith("A500", StringComparison.InvariantCultureIgnoreCase)) return "A500";
            if (model.StartsWith("A600", StringComparison.InvariantCultureIgnoreCase)) return "A600";
            if (model.StartsWith("A40", StringComparison.InvariantCultureIgnoreCase)) return "A4000";
            if (model.StartsWith("CD32", StringComparison.InvariantCultureIgnoreCase)) return "CD32";
            if (model.StartsWith("CDTV", StringComparison.InvariantCultureIgnoreCase)) return "CDTV";
            return model;
        }

        private void ConfigureAmiberryKickstart(ConfigFile coreSettings, string model)
        {
            if (SystemConfig.isOptSet("amiberry_kickstart") && !string.IsNullOrEmpty(SystemConfig["amiberry_kickstart"]) && SystemConfig["amiberry_kickstart"] != "auto")
            {
                coreSettings["amiberry_kickstart"] = SystemConfig["amiberry_kickstart"];
                return;
            }

            coreSettings["amiberry_kickstart"] = "auto";

            string rom = SystemConfig["rom"];
            if (!string.IsNullOrEmpty(rom))
            {
                string ext = Path.GetExtension(rom).ToLowerInvariant();
                if (ext == ".lha" || ext == ".lzh" || ext == ".rp9")
                    return;
            }

            string[] candidates;
            if (!_amiberryKickstarts.TryGetValue(AmiberryModelFamily(model), out candidates))
                return;

            string biosPath = AppConfig.GetFullPath("bios");
            
            if (string.IsNullOrEmpty(biosPath))
                return;

            string targetBiosPath = Path.Combine(biosPath, "amiberry");
            FileTools.TryCreateDirectory(targetBiosPath);

            foreach (var candidate in candidates)
            {
                string targetBiosToUse = Path.Combine(targetBiosPath, candidate);
                string sourceBiosToCopy = new[] { biosPath, Path.Combine(biosPath, "amiga") }.Select(d => Path.Combine(d, candidate)).FirstOrDefault(File.Exists) ?? Path.Combine(biosPath, candidate);
                if (!File.Exists(targetBiosToUse) && !File.Exists(sourceBiosToCopy))
                    continue;

                if (!File.Exists(targetBiosToUse) && File.Exists(sourceBiosToCopy))
                {
                    try
                    {
                        File.Copy(sourceBiosToCopy, targetBiosToUse, true);
                        SimpleLogger.Instance.Info("[Amiberry] Copied Kickstart for " + model + ": " + candidate);
                    }
                    catch (Exception ex)
                    {
                        SimpleLogger.Instance.Error("[Amiberry] Failed to copy Kickstart for " + model + ": " + candidate + " - " + ex.Message);
                        continue;
                    }
                }

                if (File.Exists(targetBiosToUse))
                {
                    coreSettings["amiberry_kickstart"] = targetBiosToUse;
                    SimpleLogger.Instance.Info("[Amiberry] Kickstart for " + model + ": " + targetBiosToUse);
                    return;
                }
            }

            SimpleLogger.Instance.Warning("[Amiberry] No Kickstart found for " + model + ". Expected one of: " + string.Join(", ", candidates) + " in \\bios.");
        }

        private void ConfigureCDSystemsExtRoms(string model)
        {
            string family = AmiberryModelFamily(model);

            string[] candidates;
            if (!_amiberryKickstartsExt.TryGetValue(family, out candidates))
                return;

            string biosPath = AppConfig.GetFullPath("bios");

            if (string.IsNullOrEmpty(biosPath))
                return;

            string targetBiosPath = Path.Combine(biosPath, "amiberry");
            FileTools.TryCreateDirectory(targetBiosPath);

            foreach (var candidate in candidates)
            {
                string targetBiosToUse = Path.Combine(targetBiosPath, candidate);
                string sourceBiosToCopy = new[] { biosPath, Path.Combine(biosPath, "amiga") }.Select(d => Path.Combine(d, candidate)).FirstOrDefault(File.Exists) ?? Path.Combine(biosPath, candidate);
                if (!File.Exists(targetBiosToUse) && !File.Exists(sourceBiosToCopy))
                    continue;

                if (!File.Exists(targetBiosToUse) && File.Exists(sourceBiosToCopy))
                {
                    try
                    {
                        File.Copy(sourceBiosToCopy, targetBiosToUse, true);
                        SimpleLogger.Instance.Info("[Amiberry] Copied Kickstart for " + model + ": " + candidate);
                    }
                    catch (Exception ex)
                    {
                        SimpleLogger.Instance.Error("[Amiberry] Failed to copy Kickstart for " + model + ": " + candidate + " - " + ex.Message);
                        continue;
                    }
                }

                if (File.Exists(targetBiosToUse))
                {
                    SimpleLogger.Instance.Info("[Amiberry] Kickstart for " + model + ": " + targetBiosToUse);
                    return;
                }
            }

            // The core only finds the extended ROM under its own short names and has no option
            // to point at another file, so any known name is copied under the one it looks for.
            string[] renames = family == "CD32"
                ? new[] { "kick40060.CD32.ext", "amiga-os-310-cd32-ext.rom", "CD32 Extended-ROM rev 40.60 (1993)(Commodore)(CD32).rom" }
                : new[] { "kick34005.CDTV", "amiga-os-130-cdtv-ext.rom", "CDTV Extended-ROM v1.0 (1991)(Commodore)(CDTV)[!].rom", "CDTV Extended-ROM v1.0 (1992)(Commodore)(CDTV).rom" };

            string expected = Path.Combine(targetBiosPath, candidates[0]);
            string[] searchDirs = { targetBiosPath, biosPath, Path.Combine(biosPath, "amiga") };

            string source = renames
                .SelectMany(n => searchDirs.Select(d => Path.Combine(d, n)))
                .FirstOrDefault(File.Exists);

            if (source != null)
            {
                try
                {
                    File.Copy(source, expected, true);
                    SimpleLogger.Instance.Info("[Amiberry] Copied extended ROM for " + model + ": " + source + " -> " + expected);
                    return;
                }
                catch (Exception ex)
                {
                    SimpleLogger.Instance.Error("[Amiberry] Failed to copy extended ROM " + source + " - " + ex.Message);
                }
            }

            SimpleLogger.Instance.Warning("[Amiberry] No extended ROM found for " + model + ". Expected one of: " + string.Join(", ", candidates.Concat(renames)) + " in \\bios.");
        }

        private void ConfigureAtari800(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "atari800")
                return;

            bool atari800 = (system == "atari800");
            bool xegs = (system == "xegs");

            coreSettings["atari800_cfg"] = "enabled";

            BindFeature(coreSettings, "atari800_artifacting_mode", "atari800_artifacting", "none");
            BindFeature(coreSettings, "atari800_ntscpal", "atari800_ntscpal", "NTSC");
            BindFeature(coreSettings, "atari800_resolution", "atari800_resolution", "336x240");
            BindFeature(coreSettings, "external_palette", "atari800_palette", "none");
            BindBoolFeature(coreSettings, "atari800_internalbasic", "atari800_internalbasic", "enabled", "disabled");

            if (atari800)
            {
                var romExt = Path.GetExtension(Program.SystemConfig["rom"]).ToLower();

                coreSettings["atari800_cassboot"] = (romExt == ".cas" ? "enabled" : "disabled");
                coreSettings["atari800_opt1"] = "disabled"; // detect card type

                BindFeature(coreSettings, "atari800_system", "atari800_system", "800XL (64K)", true);
                BindBoolFeature(coreSettings, "atari800_sioaccel", "atari800_sioaccel", "disabled", "enabled");
            }
            else if (xegs)
            {
                coreSettings["atari800_system"] = "XEGS";
                coreSettings["atari800_internalbasic"] = "disabled";
                coreSettings["atari800_opt1"] = "enabled";
                coreSettings["atari800_cassboot"] = "disabled";

                BindBoolFeature(coreSettings, "atari800_sioaccel", "atari800_sioaccel", "disabled", "enabled");
                BindBoolFeatureOn(coreSettings, "atarixegs_keyboard_detached", "atarixegs_keyboard_detached", "attached", "detached");
            }
            else // Atari 5200
            {
                coreSettings["atari800_system"] = "5200";
                coreSettings["atari800_opt1"] = "enabled"; // detect card type
                coreSettings["atari800_cassboot"] = "disabled";
            }

            if (SystemConfig.isOptSet("atari800_system") && !string.IsNullOrEmpty(SystemConfig["atari800_system"]))
                coreSettings["atari800_system"] = SystemConfig["atari800_system"];

            // Controls
            BindFeature(coreSettings, "atari800_opt2", "a800_control_hacks", "none");
            BindBoolFeature(coreSettings, "paddle_active", "a800_paddle", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "paddle_movement_speed", "a800_paddle_speed", "3");

            if (system == "atari5200")
            {
                BindFeature(retroarchConfig, "input_libretro_device_p1", "a800_controller1", "769");
                BindFeature(retroarchConfig, "input_libretro_device_p2", "a800_controller2", "769");
            }
            else
            {
                BindFeature(retroarchConfig, "input_libretro_device_p1", "a800_controller1", "513");
                BindFeature(retroarchConfig, "input_libretro_device_p2", "a800_controller2", "513");
            }

            if (string.IsNullOrEmpty(AppConfig["bios"]))
                return;

            var atariCfg = ConfigFile.FromFile(Path.Combine(RetroarchPath, ".atari800.cfg"), new ConfigFileOptions() { CaseSensitive = true, KeepEmptyValues = true, KeepEmptyLines = true });
            if (!atariCfg.Any())
                atariCfg.AppendLine("Atari 800 Emulator, Version 3.1.0");

            // Only point to ROMs that exist: a missing file prevents the core from falling back to its built-in AltirraOS / Altirra BASIC
            string biosPath = AppConfig.GetFullPath("bios");
            var systemRoms = new Dictionary<string, string>()
            {
                { "ROM_OS_A_PAL", "ATARIOSA.ROM" },
                { "ROM_OS_BB01R2", "ATARIXL.ROM" },
                { "ROM_BASIC_C", "ATARIBAS.ROM" },
                { "ROM_400/800_CUSTOM", "ATARIOSB.ROM" },
                { "ROM_XL/XE_CUSTOM", "ATARIXL.ROM" },
                { "ROM_5200", "5200.ROM" },
                { "ROM_5200_CUSTOM", "atari5200.ROM" }
            };

            foreach (var rom in systemRoms)
            {
                string romPath = Path.Combine(biosPath, rom.Value);
                atariCfg[rom.Key] = File.Exists(romPath) ? romPath : "";
            }

            atariCfg["OS_XL/XE_VERSION"] = "AUTO";
            atariCfg["OS_5200_VERSION"] = "AUTO";
            atariCfg["BASIC_VERSION"] = "AUTO";
            atariCfg["XEGS_GAME_VERSION"] = "AUTO";
            atariCfg["OS_400/800_VERSION"] = "AUTO";

            atariCfg["CASSETTE_FILENAME"] = null;
            atariCfg["CASSETTE_LOADED"] = "0";
            atariCfg["CARTRIDGE_FILENAME"] = null;
            atariCfg["CARTRIDGE_TYPE"] = "0";

            if (atari800)
            {
                atariCfg["MACHINE_TYPE"] = "Atari XL/XE";
                atariCfg["RAM_SIZE"] = "64";
                atariCfg["DISABLE_BASIC"] = "0";
            }
            else if (xegs)
            {
                atariCfg["MACHINE_TYPE"] = "Atari XL/XE";
                atariCfg["RAM_SIZE"] = "64";
                atariCfg["DISABLE_BASIC"] = "1";

                var rom = Program.SystemConfig["rom"];
                if (File.Exists(rom))
                {
                    atariCfg["CARTRIDGE_FILENAME"] = rom;

                    try
                    {
                        var ln = new FileInfo(rom).Length;
                        if (ln == 131072)
                            atariCfg["CARTRIDGE_TYPE"] = "14";
                        else if (ln == 65536)
                            atariCfg["CARTRIDGE_TYPE"] = "13";
                    }
                    catch { }
                }
            }
            else // Atari 5200
            {
                atariCfg["ROM_OS_A_PAL"] = "";
                atariCfg["ROM_OS_BB01R2"] = "";
                atariCfg["ROM_BASIC_C"] = "";
                atariCfg["ROM_400/800_CUSTOM"] = "";

                atariCfg["MACHINE_TYPE"] = "Atari 5200";
                atariCfg["RAM_SIZE"] = "16";
                atariCfg["DISABLE_BASIC"] = "1";
            }

            atariCfg.Save(Path.Combine(RetroarchPath, ".atari800.cfg"), false);
        }

        private void ConfigureAzahar(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "azahar")
                return;

            coreSettings["citra_use_libretro_save_path"] = "LibRetro Default";

            BindFeature(coreSettings, "citra_audio_emulation", "azaharlr_audio_emulation", "hle");
            BindFeature(coreSettings, "citra_resolution_factor", "azaharlr_resolution_factor", "1");
            BindFeature(coreSettings, "citra_is_new_3ds", "azaharlr_is_new_3ds", "New 3DS");
            BindFeature(coreSettings, "citra_layout_option", "azaharlr_layout_option", "default");
            BindBoolFeature(coreSettings, "citra_swap_screen", "azaharls_swap_screen", "Bottom", "Top");
            BindFeature(coreSettings, "citra_swap_screen_mode", "azaharlr_swap_screen_mode", "Toggle");
            BindBoolFeature(coreSettings, "citra_use_hw_shader", "azaharlr_use_hw_shaders", "disabled", "enabled");
            BindBoolFeatureOn(coreSettings, "citra_shaders_accurate_mul", "azaharlr_shaders_accurate_mul", "enabled", "disabled");
            BindFeature(coreSettings, "citra_texture_filter", "azaharlr_texture_filter", "none");
            BindBoolFeature(coreSettings, "citra_custom_textures", "azaharlr_custom_textures", "enabled", "disabled");
            BindFeature(coreSettings, "citra_texture_sampling", "azaharlr_texture_sampling", "GameControlled");
            BindFeature(coreSettings, "citra_region_value", "azaharlr_region_value", "Auto");
            BindFeature(coreSettings, "citra_language_value", "azaharlr_language", "English");
            BindBoolFeature(coreSettings, "citra_use_virtual_sd", "azaharlr_use_virtual_sd", "disabled", "enabled");
            BindFeature(coreSettings, "citra_graphics_api", "azaharlr_graphics_api", "Auto");
            BindBoolFeature(coreSettings, "citra_enable_mouse_touchscreen", "azaharlr_mouse_touchscreen", "disabled", "enabled");
            BindFeature(coreSettings, "citra_analog_function", "azaharlr_analog_function", "c_stick_and_touchscreen");
            BindBoolFeatureOn(coreSettings, "citra_enable_touch_pointer_timeout", "azaharlr_enable_touch_pointer_timeout", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "citra_analog_deadzone", "azaharlr_analog_deadzone", "15");
            BindBoolFeatureOn(coreSettings, "citra_enable_motion", "azaharlr_enable_motion", "enabled", "disabled");

            string emuNandPath = Path.Combine(AppConfig.GetFullPath("saves"), "3ds", "azahar", "nand");
            if (!Directory.Exists(emuNandPath)) try { Directory.CreateDirectory(emuNandPath); }
                catch { }
            string nandPath = Path.Combine(emuNandPath, "data", "00000000000000000000000000000000", "sysdata", "00010017", "00000000", "config");
            if (File.Exists(nandPath))
                AzaharGenerator.Write3DSnand(nandPath, true);
        }

        private void ConfigureB2(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "b2")
                return;

            coreSettings["b2_autoboot"] = "true";
            BindFeature(coreSettings, "b2_model", "b2_model", "B/Acorn 1770");
        }

        private void ConfigureBennuGD(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "bennugd")
                return;

            BindFeature(coreSettings, "bennugd_override_scaling", "bennugd_override_scaling", "off");
            BindBoolFeature(coreSettings, "bennugd_force_frame_limiter", "bennugd_force_frame_limiter", "true", "false");
        }

        private void ConfigureBK(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "bk")
                return;

            // Disk images need a model with a floppy controller
            string defaultModel = "BK-0010";
            string ext = Path.GetExtension(SystemConfig["rom"] ?? "").ToLowerInvariant();
            if (ext == ".img" || ext == ".dsk" || ext == ".bkd")
                defaultModel = "BK-0010.01 + FDD";

            BindFeature(coreSettings, "bk_model", "bk_model", defaultModel);
            BindFeature(coreSettings, "bk_peripheral", "bk_peripheral", "none");
            BindFeature(coreSettings, "bk_aspect_ratio", "bk_aspect_ratio", "1:1");
            BindFeature(coreSettings, "bk_keyboard_type", "bk_keyboard_type", "poll");
            BindFeature(coreSettings, "bk_layout", "bk_layout", "qwerty");
            BindBoolFeature(coreSettings, "bk_doublespeed", "bk_doublespeed", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "bk_color", "bk_color", "enabled", "disabled");
        }

        private void ConfigureBoom3(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "boom3")
                return;

            BindFeature(coreSettings, "doom_resolution", "boom3_resolution", "1920x1080");
            BindFeature(coreSettings, "doom_machine_spec", "boom3_quality", "auto");
            BindFeature(coreSettings, "doom_framerate", "boom3_framerate", "auto");
            BindBoolFeatureOn(coreSettings, "doom_invert_y_axis", "boom3_invert_axis", "enabled", "disabled");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "Doom3ControllerP1", "1");
        }

        private void ConfigureBlueMsx(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "bluemsx")
                return;

            coreSettings["bluemsx_overscan"] = (system == "msx2" || system == "msx2+" || system == "msxturbor") ? "MSX2" : "enabled";

            if (system == "spectravideo")
                coreSettings["bluemsx_msxtype"] = "SVI - Spectravideo SVI-328 MK2";
            else if (system == "colecovision")
                coreSettings["bluemsx_msxtype"] = "ColecoVision";
            else if (system == "msx1")
                coreSettings["bluemsx_msxtype"] = "MSX";
            else if (system == "msx2")
                coreSettings["bluemsx_msxtype"] = "MSX2";
            else if (system == "msx2+")
                coreSettings["bluemsx_msxtype"] = "MSX2+";
            else if (system == "msxturbor")
                coreSettings["bluemsx_msxtype"] = "MSXturboR";
            else
                coreSettings["bluemsx_msxtype"] = "Auto";

            BindFeature(coreSettings, "bluemsx_cartmapper", "bluemsx_cartmapper", "Auto");

            if (SystemConfig.isOptSet("bluemsx_msxtype") && !string.IsNullOrEmpty(SystemConfig["bluemsx_msxtype"]))
                coreSettings["bluemsx_msxtype"] = SystemConfig["bluemsx_msxtype"];

            BindFeature(coreSettings, "bluemsx_vdp_synctype", "bluemsx_vdp_synctype", "Auto");
            BindBoolFeature(coreSettings, "bluemsx_nospritelimits", "bluemsx_nospritelimits", "ON", "OFF");

            // Controls
            BindFeature(retroarchConfig, "input_libretro_device_p1", "bluemsx_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "bluemsx_controller2", "1");
        }

        private void Configurebsnes(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "bsnes_hd_beta" && core != "bsnes")
                return;

            if (SystemConfig.isOptSet("bsnes_mode7_scale") && !string.IsNullOrEmpty(SystemConfig["bsnes_mode7_scale"]))
            {
                if (SystemConfig["bsnes_mode7_scale"].ToIntegerString() == "0")
                    coreSettings["bsnes_mode7_scale"] = "disable";
                else
                    coreSettings["bsnes_mode7_scale"] = SystemConfig["bsnes_mode7_scale"].ToIntegerString() + "x";
            }
            else
                coreSettings["bsnes_mode7_scale"] = core == "bsnes_hd_beta" ? "2x" : "1x";

            //bsnes only
            if (core == "bsnes")
            {
                BindBoolFeature(coreSettings, "bsnes_mode7_perspective", "bsnes_mode7_perspective", "OFF", "ON");
                BindBoolFeature(coreSettings, "bsnes_mode7_supersample", "bsnes_mode7_supersample", "ON", "OFF");
                BindFeature(coreSettings, "bsnes_aspect_ratio", "bsnes_aspect_ratio", "Auto");
                BindFeature(coreSettings, "bsnes_video_filter", "bsnes_video_filter", "None");
            }
            //bsnes-hd-beta
            else
            {
                BindFeature(coreSettings, "bsnes_mode7_perspective", "bsnes_mode7_perspective", "auto (wide)");
                BindBoolFeature(coreSettings, "bsnes_ppu_show_overscan", "bsnes_ppu_show_overscan", "ON", "OFF");
                if (SystemConfig.isOptSet("bsnes_mode7_supersample") && !string.IsNullOrEmpty(SystemConfig["bsnes_mode7_supersample"]))
                {
                    if (SystemConfig["bsnes_mode7_supersample"].ToIntegerString() == "0")
                        coreSettings["bsnes_mode7_supersample"] = "none";
                    else
                        coreSettings["bsnes_mode7_supersample"] = SystemConfig["bsnes_mode7_supersample"].ToIntegerString() + "x";
                }
                else
                    coreSettings["bsnes_mode7_supersample"] = "2x";
            }

            // Super Game Boy cartridge : SGB1.sfc, or SGB2.sfc when it is the only one present
            string sgbPath = AppConfig.GetFullPath("bios");
            coreSettings["bsnes_sgb_bios"] = !File.Exists(Path.Combine(sgbPath, "SGB1.sfc")) && File.Exists(Path.Combine(sgbPath, "SGB2.sfc")) ? "SGB2.sfc" : "SGB1.sfc";

            BindBoolFeature(coreSettings, "bsnes_blur_emulation", "bsnes_blur_emulation", "ON", "OFF");
            BindBoolFeature(coreSettings, "bsnes_hotfixes", "bsnes_hotfixes", "ON", "OFF");
            BindBoolFeature(coreSettings, "bsnes_cpu_fastmath", "bsnes_cpu_fastmath", "ON", "OFF");

            if (SystemConfig.isOptSet("bsnes_run_ahead_frames") && !string.IsNullOrEmpty(SystemConfig["bsnes_run_ahead_frames"]))
            {
                if (SystemConfig["bsnes_run_ahead_frames"].ToIntegerString() == "0")
                    coreSettings["bsnes_run_ahead_frames"] = "OFF";
                else
                    coreSettings["bsnes_run_ahead_frames"] = SystemConfig["bsnes_run_ahead_frames"].ToIntegerString();
            }
            else
                coreSettings["bsnes_run_ahead_frames"] = "OFF";
            
            BindBoolFeature(coreSettings, "bsnes_ppu_no_sprite_limit", "bsnes_ppu_no_sprite_limit", "ON", "OFF");

            // Overclock (1 setting for all)
            if (SystemConfig.isOptSet("bsnes_overclock") && !string.IsNullOrEmpty(SystemConfig["bsnes_overclock"]))
            {
                coreSettings["bsnes_cpu_overclock"] = SystemConfig["bsnes_overclock"].ToIntegerString();
                coreSettings["bsnes_cpu_sa1_overclock"] = SystemConfig["bsnes_overclock"].ToIntegerString();
                coreSettings["bsnes_cpu_sfx_overclock"] = SystemConfig["bsnes_overclock"].ToIntegerString();
            }
            else
            {
                coreSettings["bsnes_cpu_overclock"] = "100";
                coreSettings["bsnes_cpu_sa1_overclock"] = "100";
                coreSettings["bsnes_cpu_sfx_overclock"] = "100";
            }

            // Controls : multitap in port 2 from player 3, as with snes9x
            BindFeature(retroarchConfig, "input_libretro_device_p1", "SnesControllerP1", "1");
            if (SystemConfig.isOptSet("SnesControllerP2"))
                BindFeature(retroarchConfig, "input_libretro_device_p2", "SnesControllerP2", "1");
            else
                retroarchConfig["input_libretro_device_p2"] = this.Controllers.Count > 2 ? "257" : "1";
            if (SystemConfig["SnesControllerP2"] == "2")
                retroarchConfig["input_player2_mouse_index"] = "0";

            if (SystemConfig.getOptBoolean("use_guns"))
            {
                string gunId = "260";

                var gunInfo = Program.GunGames.FindGunGame(system, SystemConfig["rom"]);
                if (gunInfo != null && gunInfo.GunType == "justifier")
                    gunId = "516";

                if (core == "bsnes")
                {
                    coreSettings["bsnes_touchscreen_lightgun_superscope_reverse"] = (gunInfo != null && gunInfo.ReversedButtons ? "ON" : "OFF");
                    coreSettings["bsnes_touchscreen_lightgun"] = "ON";
                }

                SetupLightGuns(retroarchConfig, gunId, core, 2);
            }
        }

        private void Configurebsnesjg(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "bsnes-jg")
                return;

            BindFeature(coreSettings, "bsnes_jg_aspect", "bsnes_jg_aspect", "Auto");
            BindFeature(coreSettings, "bsnes_jg_rsqual", "bsnes_jg_rsqual", "fast");
            BindFeatureSlider(coreSettings, "bsnes_jg_runahead", "bsnes_jg_runahead", "0");
            BindBoolFeature(coreSettings, "bsnes_jg_hotfixes", "bsnes_jg_hotfixes", "on", "off");

            // Controls : multitap in port 2 from player 3, as with snes9x
            BindFeature(retroarchConfig, "input_libretro_device_p1", "SnesControllerP1", "1");
            if (SystemConfig.isOptSet("SnesControllerP2"))
                BindFeature(retroarchConfig, "input_libretro_device_p2", "SnesControllerP2", "1");
            else
                retroarchConfig["input_libretro_device_p2"] = this.Controllers.Count > 2 ? "257" : "1";
            if (SystemConfig["SnesControllerP2"] == "2")
                retroarchConfig["input_player2_mouse_index"] = "0";

            // Gun configuration
            if (SystemConfig.getOptBoolean("use_guns"))
            {
                string gunId = "260";

                var gunInfo = Program.GunGames.FindGunGame(system, SystemConfig["rom"]);
                if (gunInfo != null && gunInfo.GunType == "justifier")
                    gunId = "516";

                SetupLightGuns(retroarchConfig, gunId, core, 2);
            }
        }

        private void ConfigureCannonball(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "cannonball")
                return;

            BindBoolFeatureOn(coreSettings, "cannonball_analog", "cannonball_analog", "ON", "OFF");
            BindFeature(coreSettings, "cannonball_gear", "cannonball_gear", "Automatic");
            BindBoolFeatureOn(coreSettings, "cannonball_video_hires", "cannonball_video_hires", "ON", "OFF");
            BindBoolFeatureOn(coreSettings, "cannonball_video_widescreen", "cannonball_video_widescreen", "ON", "OFF");
        }

        private void ConfigureCap32(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "cap32")
                return;

            coreSettings["cap32_autorun"] = "enabled";
            
            // disable autorun if m3u file contains #COMMAND
            string rom = SystemConfig["rom"];
            if (Path.GetExtension(rom).ToLower() == ".m3u")
            {
                string[] lines = File.ReadAllLines(rom);

                if (lines.Length > 0 && lines.Any(line => line.StartsWith("#COMMAND")))
                    coreSettings["cap32_autorun"] = "disabled";
            }            

            // Virtual Keyboard by default (select+start) change to (start+Y)
            BindFeature(coreSettings, "cap32_combokey", "cap32_combokey", "y");
            BindBoolFeature(coreSettings, "cap32_keyboard_transparency", "cap32_keyboard_transparency", "enabled", "disabled");

            //  Auto Select Model
            if (system == "gx4000")
                coreSettings["cap32_model"] = "6128+";
            else
                BindFeature(coreSettings, "cap32_model", "cap32_model", "6128");

            BindFeature(coreSettings, "cap32_lang_layout", "cap32_lang_layout", "english");
            BindFeature(coreSettings, "cap32_ram", "cap32_ram", "128");
            BindBoolFeature(coreSettings, "cap32_floppy_sound", "cap32_floppy_sound", "disabled", "enabled");
            BindFeature(coreSettings, "cap32_gfx_colors", "cap32_gfx_colors", "16bit");
            BindFeature(coreSettings, "cap32_scr_tube", "cap32_scr_tube", "color");
            BindFeatureSlider(coreSettings, "cap32_scr_intensity", "cap32_scr_intensity", "8");

            // Controls
            BindFeature(retroarchConfig, "input_libretro_device_p1", "cap32_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "cap32_controller2", "1");

            BindFeature(coreSettings, "cap32_lightgun_input", "cap32_lightgun_input", "disabled");
            BindBoolFeature(coreSettings, "cap32_lightgun_show", "cap32_lightgun_show", "enabled", "disabled");

            SetupLightGuns(retroarchConfig, "260", core, 1);
        }

        private void ConfigureCemu(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "cemu")
                return;

            Dictionary<string, string> cemuLanguageMap = new Dictionary<string, string>()
            {
                { "0", "Japanese" },
                { "1", "English" },
                { "2", "French" },
                { "3", "German" },
                { "4", "Italian" },
                { "5", "Spanish" },
                { "6", "Chinese" },
                { "7", "Korean" },
                { "8", "Dutch" },
                { "9", "Portuguese" },
                { "10", "Russian" },
                { "11", "Taiwanese" }
            };

            coreSettings["cemu_convert_to_wua"] = "disabled";

            // GRAPHICS API
            string cemuGpuApi = SystemConfig.GetValueOrDefault("cemulr_gpu_api", "OpenGL");
            coreSettings["cemu_gpu_api"] = cemuGpuApi;

            if (cemuGpuApi == "Vulkan")
                retroarchConfig["video_driver"] = "vulkan";
            else
                retroarchConfig["video_driver"] = "glcore";

            _coreVideoDriverForce = true;

            // VIDEO
            BindFeature(coreSettings, "cemu_internal_resolution", "cemulr_internal_resolution", "1280x720");
            BindFeature(coreSettings, "cemu_upscale_filter", "cemulr_upscale_filter", "linear");
            BindFeature(coreSettings, "cemu_downscale_filter", "cemulr_downscale_filter", "linear");
            BindFeature(coreSettings, "cemu_fullscreen_scaling", "cemulr_fullscreen_scaling", "keep_aspect");
            BindBoolFeature(coreSettings, "cemu_skip_draw_on_dupe", "cemulr_skip_draw_on_dupe", "enabled", "disabled");
            BindBoolFeature(coreSettings, "cemu_bc1_16bit", "cemulr_bc1_16bit", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "cemu_onscreen_notifications", "cemulr_osd", "enabled", "disabled");

            // SHADERS
            BindBoolFeatureOn(coreSettings, "cemu_async_shader_compile", "cemulr_async_shader_compile", "enabled", "disabled");
            BindFeature(coreSettings, "cemu_precompiled_shaders", "cemulr_precompiled_shaders", "auto");
            BindBoolFeatureOn(coreSettings, "cemu_accurate_shader_mul", "cemulr_accurate_shader_mul", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "cemu_shader_fast_math", "cemulr_shader_fast_math", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "cemu_gx2drawdone_sync", "cemulr_gx2drawdone_sync", "enabled", "disabled");

            // SYSTEM
            BindFeature(coreSettings, "cemu_cpu_mode", "cemulr_cpu_mode", "auto");
            BindFeature(coreSettings, "cemu_thread_quantum", "cemulr_thread_quantum", "45000");

            if (SystemConfig.isOptSet("wiiu_language") && !string.IsNullOrEmpty(SystemConfig["wiiu_language"]) && cemuLanguageMap.ContainsKey(SystemConfig["wiiu_language"]))
                coreSettings["cemu_console_language"] = cemuLanguageMap[SystemConfig["wiiu_language"]];
            else
                coreSettings["cemu_console_language"] = cemuLanguageMap.TryGetValue(CemuGenerator.GetDefaultWiiULanguage(), out string cemuLanguage) ? cemuLanguage : "English";

            // AUDIO
            BindFeature(coreSettings, "cemu_audio_latency", "cemulr_audio_latency", "2");

            // GAMEPAD SCREEN
            string cemuLayout = SystemConfig.GetValueOrDefault("cemulr_screen_layout", "Default Screen");

            if (cemuLayout == "switchable")
            {
                coreSettings["cemu_number_of_screen_layouts"] = "2";
                coreSettings["cemu_screen_layout1"] = "Default Screen";
                coreSettings["cemu_screen_layout2"] = "GamePad Screen";
                BindFeature(coreSettings, "cemu_next_screen_layout_button", "cemulr_layout_button", "L + R + L2 + R2 + L3 + R3");
            }
            else
            {
                coreSettings["cemu_number_of_screen_layouts"] = "1";
                coreSettings["cemu_screen_layout1"] = cemuLayout;
                coreSettings["cemu_screen_layout2"] = "GamePad Screen";
                coreSettings["cemu_next_screen_layout_button"] = "Disabled";
            }

            coreSettings["cemu_screen_layout3"] = "Side by Side";
            coreSettings["cemu_screen_layout4"] = "Top Bottom";
            coreSettings["cemu_screen_layout5"] = "Picture in Picture";

            BindFeature(coreSettings, "cemu_drc_position", "cemulr_drc_position", "normal");

            // EMULATED USB DEVICES
            BindBoolFeature(coreSettings, "cemu_emulate_skylander_portal", "cemulr_skylander_portal", "enabled", "disabled");
            BindBoolFeature(coreSettings, "cemu_emulate_infinity_base", "cemulr_infinity_base", "enabled", "disabled");
            BindBoolFeature(coreSettings, "cemu_emulate_dimensions_toypad", "cemulr_dimensions_toypad", "enabled", "disabled");

            // CONTROLS
            // Wii Remote 257, Pro Controller 513, Classic 769,
            // GamePad + Wii Remote 1025, Wii Remote sideways 1281,
            // GamePad + Wii Remote sideways 1537.
            BindFeature(retroarchConfig, "input_libretro_device_p1", "cemulr_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "cemulr_controller2", "0");
            BindFeature(retroarchConfig, "input_libretro_device_p3", "cemulr_controller3", "0");
            BindFeature(retroarchConfig, "input_libretro_device_p4", "cemulr_controller4", "0");

            // Disable Debug logging
            coreSettings["cemu_log_filesystem"] = "disabled";
            coreSettings["cemu_log_thread_sync"] = "disabled";
            coreSettings["cemu_log_thread_dump"] = "disabled";
            coreSettings["cemu_log_system_api"] = "disabled";
            coreSettings["cemu_log_texture_memory"] = "disabled";
            coreSettings["cemu_log_input_api"] = "disabled";
        }

        private void ConfigureCitra(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "citra")
                return;

            Dictionary<string, string> citraLanguageMap = new Dictionary<string, string>()
            {
                { "0", "Japanese" },
                { "1", "English" },
                { "2", "French" },
                { "5", "Spanish" },
                { "3", "German" },
                { "4", "Italian" },
                { "8", "Dutch" },
                { "9", "portuguese" },
                { "10", "russian" },
                { "7", "Korean" },
                { "11", "Traditional Chinese" },
                { "6", "Simplified Chinese" }
            };

            coreSettings["citra_use_libretro_save_path"] = "LibRetro Default";
            coreSettings["citra_is_new_3ds"] = "New 3DS";

            if (SystemConfig.isOptSet("citralr_layout_option"))
            {
                coreSettings["citra_layout_option"] = SystemConfig["citralr_layout_option"];
                if ((SystemConfig["citralr_layout_option"] == "Large Screen, Small Screen") && !SystemConfig.isOptSet("ratio") && !SystemConfig.isOptSet("bezel"))
                {
                    retroarchConfig["aspect_ratio_index"] = "1";
                    SystemConfig["bezel"] = "none";
                }
                else if ((SystemConfig["citralr_layout_option"] == "Single Screen Only") && !SystemConfig.isOptSet("ratio") && !SystemConfig.isOptSet("bezel"))
                {
                    retroarchConfig["aspect_ratio_index"] = "2";
                    SystemConfig["bezel"] = "none";
                }
                else if ((SystemConfig["citralr_layout_option"] == "Side by Side") && !SystemConfig.isOptSet("ratio") && !SystemConfig.isOptSet("bezel"))
                {
                    retroarchConfig["aspect_ratio_index"] = "4";
                    SystemConfig["bezel"] = "none";
                }
                else
                    SystemConfig["bezel"] = SystemConfig["bezel"];
            }
            else
                coreSettings["citra_layout_option"] = "Default Top-Bottom Screen";

            BindFeature(coreSettings, "citra_region_value", "citra_region_value", "Auto");
            
            if (SystemConfig.isOptSet("n3ds_language") && !string.IsNullOrEmpty(SystemConfig["n3ds_language"]) && citraLanguageMap.ContainsKey(SystemConfig["n3ds_language"]))
                coreSettings["citra_language"] = citraLanguageMap[SystemConfig["n3ds_language"]];
            else
                coreSettings["citra_language"] = "English";

            BindFeature(coreSettings, "citra_resolution_factor", "citralr_resolution_factor", "1x (Native)");
            BindFeature(coreSettings, "citra_texture_filter", "citralr_texture_filter", "none");
            BindBoolFeature(coreSettings, "citra_swap_screen", "citra_swap_screen", "Bottom", "Top");
            BindBoolFeature(coreSettings, "citra_custom_textures", "citra_custom_textures", "enabled", "disabled");
            BindBoolFeature(coreSettings, "citra_use_hw_shaders", "citra_use_hw_shaders", "disabled", "enabled");
            BindBoolFeature(coreSettings, "citra_use_virtual_sd", "citra_use_virtual_sd", "disabled", "enabled");

            BindFeature(coreSettings, "citra_analog_function", "citra_analog_function", "C-Stick and Touchscreen Pointer");
            BindBoolFeature(coreSettings, "citra_mouse_touchscreen", "citra_mouse_touchscreen", "disabled","enabled");
            BindBoolFeature(coreSettings, "citra_render_touchscreen", "citra_render_touchscreen", "enabled", "disabled");

            string emuNandPath = Path.Combine(AppConfig.GetFullPath("saves"), "3ds", "Citra", "nand");
            string nandPath = Path.Combine(emuNandPath, "data", "00000000000000000000000000000000", "sysdata", "00010017", "00000000", "config");
            if (File.Exists(nandPath))
                CitraGenerator.Write3DSnand(nandPath);
        }

        private void ConfigureCraft(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "craft")
                return;

            BindFeature(coreSettings, "craft_resolution", "craft_resolution", "640x480");
            BindBoolFeature(coreSettings, "craft_show_info_text", "craft_show_info_text", "enabled", "disabled");
            BindBoolFeature(coreSettings, "craft_inverted_aim", "craft_inverted_aim", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "craft_draw_distance", "craft_draw_distance", "10");
            BindFeatureSlider(coreSettings, "craft_field_of_view", "craft_field_of_view", "65");
        }

        private void ConfigureCrocoDS(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "crocods")
                return;

            // Controls
            BindFeature(retroarchConfig, "input_libretro_device_p1", "crocods_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "crocods_controller2", "1");
        }

        private void ConfigureDice(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "dice")
                return;

            // Controls
            BindBoolFeature(coreSettings, "dice_use_mouse_pointer_for_paddle_1", "dice_mouse_paddle", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dice_paddle_joystick_absolute", "dice_paddle_absolute", "enabled", "disabled");
        }

        private void ConfigureDesmume(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "desmume" && core != "desmume2015")
                return;

            coreSettings["desmume_pointer_mouse"] = "enabled";
            coreSettings["desmume_pointer_type"] = "mouse";

            BindFeature(coreSettings, "desmume_cpu_mode", "desmume_cpu_mode", "interpreter");

            if (SystemConfig["desmume_rightanalog"] == "0")
                coreSettings["desmume_pointer_device_r"] = "none";
            else
                coreSettings["desmume_pointer_device_r"] = "emulated";

            BindFeature(coreSettings, "desmume_internal_resolution", "desmume_internal_resolution", "256x192");
            BindFeature(coreSettings, "desmume_screens_layout", "desmume_screens_layout", "top/bottom");

            if (SystemConfig.isOptSet("desmume_screens_gap") && !string.IsNullOrEmpty(SystemConfig["desmume_screens_gap"]))
            {
                string gap = SystemConfig["desmume_screens_gap"].ToIntegerString();
                coreSettings["desmume_screens_gap"] = gap;
            }
            else
                coreSettings["desmume_screens_gap"] = "0";

            BindFeature(coreSettings, "desmume_hybrid_showboth_screens", "desmume_hybrid_showboth_screens", "enabled");
            BindFeature(coreSettings, "desmume_firmware_language", "desmume_firmware_language", "Auto");
            
            if (core == "desmume")
            {
                coreSettings["desmume_hybrid_layout_scale"] = "enabled";
                BindBoolFeature(coreSettings, "desmume_use_external_bios", "desmume_use_external_bios", "enabled", "disabled");
                BindBoolFeature(coreSettings, "desmume_boot_into_bios", "desmume_boot_into_bios", "enabled", "disabled");
                BindFeature(coreSettings, "desmume_hybrid_layout_ratio", "desmume_hybrid_layout_ratio", "3:1");
                BindFeature(coreSettings, "desmume_gfx_texture_scaling", "desmume_gfx_texture_scaling", "1");

                // Force interpreter if boot to bios is active
                if (SystemConfig.isOptSet("desmume_boot_into_bios") && SystemConfig.getOptBoolean("desmume_boot_into_bios"))
                    coreSettings["desmume_cpu_mode"] = "interpreter";

                // OpenGL options
                BindBoolFeature(coreSettings, "desmume_opengl_mode", "desmume_opengl_mode", "enabled", "disabled");
                BindFeature(coreSettings, "desmume_color_depth", "desmume_color_depth", "16-bit");
                BindFeature(coreSettings, "desmume_gfx_multisampling", "desmume_gfx_multisampling", "disabled");
                BindBoolFeature(coreSettings, "desmume_gfx_texture_smoothing", "desmume_gfx_texture_smoothing", "enabled", "disabled");
            }

            else if (core == "desmume2015")
            {
                coreSettings["desmume_hybrid_layout_scale"] = "3";
            }
        }

        // Synchronize gamesettings ini files from dolphin standalone to libretro core
        private void DolphinSyncCheats(string system)
        {
            try
            {
                string sourcePath = Path.Combine(AppConfig.GetFullPath("dolphin-emu"), "User", "GameSettings");
                string targetPath = Path.Combine(AppConfig.GetFullPath("saves"), system, "dolphin-emu", "User", "GameSettings");

                if (!Directory.Exists(targetPath))
                    try { Directory.CreateDirectory(targetPath); } catch { }

                foreach (var file in Directory.GetFiles(sourcePath, "*.ini"))
                {
                    string fileName = Path.GetFileName(file);
                    try
                    {
                        if (!File.Exists(Path.Combine(targetPath, fileName)))
                            try { File.Copy(file, Path.Combine(targetPath, fileName), true); } catch { }
                        else
                        {
                            var sourceInfo = new FileInfo(file);
                            var destInfo = new FileInfo(Path.Combine(targetPath, fileName));

                            if (sourceInfo.LastWriteTimeUtc > destInfo.LastWriteTimeUtc)
                                try { File.Copy(file, Path.Combine(targetPath, fileName), true); } catch { }
                        }
                    }
                    catch { }
                }
            }
            catch
            { }
        }

        private void ConfigureDolphin(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "dolphin")
                return;

            string rom = SystemConfig["rom"];
            var gameInfo = GameInfo.FromFile(rom, system) ?? GameInfo.FromDolphinTool(rom,
                Path.Combine(AppConfig.GetFullPath("bios"), "dolphin-emu", "DolphinTool.exe"),
                Path.Combine(AppConfig.GetFullPath("dolphin-emu"), "DolphinTool.exe"));
            string gameID = gameInfo != null ? gameInfo.TitleId : null;

            if (gameInfo != null)
                SimpleLogger.Instance.Info("[INFO] Game: " + gameInfo);
            else
                SimpleLogger.Instance.Info("[WARNING] Unable to get GameID for current game");

            coreSettings["dolphin_save_load_settings"] = "disabled";

            BindFeature(coreSettings, "dolphin_aspect_ratio", "dolphin_aspect_ratio", "0");
            BindBoolFeature(coreSettings, "dolphin_main_mmu", "enable_mmu", "enabled", "disabled");
            BindFeature(coreSettings, "dolphin_cpu_core", "dolphin_cpu_core", "1");
            BindFeature(coreSettings, "dolphin_efb_scale", "dolphin_efb_scale", "1");
            BindBoolFeature(coreSettings, "dolphin_wait_for_shaders", "dolphin_wait_for_shaders", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_enhance_hdr_output", "enable_hdr", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_gpu_texture_decoding", "dolphin_gpu_texture_decoding", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_crop_overscan", "dolphin_crop_overscan", "enabled", "disabled");
            BindFeature(coreSettings, "dolphin_shader_compilation_mode", "dolphin_shader_compilation_mode", "0");
            BindFeature(coreSettings, "dolphin_max_anisotropy", "dolphin_max_anisotropy", "0");
            BindFeature(coreSettings, "dolphin_anti_aliasing", "dolphin_anti_aliasing", "0");
            BindFeature(coreSettings, "dolphin_force_texture_filtering_mode", "dolphin_force_texture_filtering_mode", "0");
            BindBoolFeature(coreSettings, "dolphin_widescreen_hack", "dolphin_widescreen_hack", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_vertex_rounding", "VertexRounding", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_vi_skip", "VISkip", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "dolphin_xfb_to_texture_enable", "dolphin_xfbtotexture", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_fast_texture_sampling", "manual_texture_sampling", "disabled", "enabled");
            BindBoolFeature(coreSettings, "dolphin_load_custom_textures", "dolphin_load_custom_textures", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_cache_custom_textures", "dolphin_cache_custom_textures", "enabled", "disabled");
            BindFeature(coreSettings, "dolphin_language", "dolphin_language", "1");
            BindBoolFeature(coreSettings, "dolphin_pal60", "dolphin_pal60", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_cheats_enabled", "dolphin_cheats_enabled", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_immediate_xfb", "dolphin_immediatexfb", "enabled", "disabled");
            BindFeature(coreSettings, "dolphin_cpu_clock_rate", "dolphin_cpu_clock_rate", "1.00");
            BindBoolFeature(coreSettings, "dolphin_fast_disc_speed", "dolphin_fast_disc_speed", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_main_accurate_cpu_cache", "dolphin_main_accurate_cpu_cache", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_bbox_enabled", "dolphin_bbox_enabled", "enabled", "disabled");
            BindFeature(coreSettings, "dolphin_dsp_hle", "dolphin_dsp_hle", "enabled");
            BindFeature(coreSettings, "dolphin_texture_cache_accuracy", "dolphin_texture_cache_accuracy", "128");
            BindFeature(coreSettings, "dolphin_enhance_output_resampling", "dolphin_enhance_output_resampling", "0");
            BindBoolFeature(coreSettings, "dolphin_pixel_lighting", "dolphin_pixel_lighting", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_mipmap_detection", "dolphin_mipmap_detection", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "dolphin_disable_copy_filter", "dolphin_disable_copy_filter", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "dolphin_force_true_color", "dolphin_force_true_color", "enabled", "disabled");

            if (SystemConfig.getOptBoolean("dolphin_cheats_enabled"))
                DolphinSyncCheats(system);
            
            BindBoolFeature(coreSettings, "dolphin_main_cpu_thread", "dolphin_cputhread", "enabled", "disabled");
            BindBoolFeature(coreSettings, "dolphin_osd_enabled", "dolphin_osd_enabled", "enabled", "disabled");

            // gamecube
            if (system == "gamecube" || system == "gc")
            {
                BindBoolFeatureOn(coreSettings, "dolphin_skip_gc_bios", "skip_bios", "enabled", "disabled");
                string gcSavesPath = Path.Combine(AppConfig.GetFullPath("saves"), "gamecube", "dolphin-emu", "User", "GC");
                DolphinGenerator.SyncGCSaves(gcSavesPath);
            }

            BindBoolFeature(coreSettings, "dolphin_enable_rumble", "dolphin_enable_rumble", "enabled", "disabled");

            // wii
            if (system == "wii")
            {
                if (SystemConfig.isOptSet("dolphin_widescreen"))
                    coreSettings["dolphin_widescreen"] = SystemConfig.getOptBoolean("dolphin_widescreen") ? "enabled" : "disabled";
                else
                    coreSettings["dolphin_widescreen"] = (_isWidescreen || !SystemConfig.isOptSet("ratio")) ? "enabled" : "disabled";

                BindBoolFeature(coreSettings, "dolphin_progressive_scan", "dolphin_progressive_scan", "enabled", "disabled");
                BindBoolFeature(coreSettings, "dolphin_disc_based_games_boot_to_wii_menu", "dolphin_disc_based_games_boot_to_wii_menu", "enabled", "disabled");

                BindFeature(coreSettings, "dolphin_sensor_bar_position", "dolphin_sensor_bar_position", "0");
                BindBoolFeature(coreSettings, "dolphin_wiimote_continuous_scanning", "dolphin_nowiimotescan", "disabled", "enabled");
                BindBoolFeature(coreSettings, "dolphin_bluetooth_passthrough", "dolphin_bt_pass", "enabled", "disabled");
                BindFeature(coreSettings, "dolphin_ir_modifier", "dolphin_ir_modifier", "None");
                BindFeature(coreSettings, "dolphin_swing_modifier", "dolphin_swing_modifier", "Disabled");
                BindFeature(coreSettings, "dolphin_ir_mode", "dolphin_ir_mode", "1");   
                BindFeatureSlider(coreSettings, "dolphin_ir_offset", "dolphin_ir_offset", "0", 0);
                BindFeatureSlider(coreSettings, "dolphin_ir_deadzone", "dolphin_ir_deadzone", "0", 0);
                BindFeatureSlider(coreSettings, "dolphin_swing_angle", "dolphin_swing_angle", "90", 0);
                BindBoolFeature(coreSettings, "dolphin_alt_gc_ports_on_wii", "dolphin_alt_gc_ports_on_wii", "enabled", "disabled");
            }

            // Triforce
            if (system == "triforce" && !string.IsNullOrEmpty(gameID))
            {
                string gameIniFile = Path.Combine(AppConfig.GetFullPath("saves"), "triforce", "dolphin-emu", "User", "GameSettings", gameID + ".ini");

                using (var ini = new IniFile(gameIniFile, IniOptions.UseSpaces | IniOptions.AllowRawLines))
                {
                    DolphinGenerator.ApplyTriforcePatches(ini, gameID, false);
                }
            }

            if (system == "triforce")
            {
                coreSettings["dolphin_skip_gc_bios"] = "enabled";
                if (SystemConfig.isOptSet("dolphin_cheats_enabled") && !SystemConfig.getOptBoolean("dolphin_cheats_enabled"))
                    coreSettings["dolphin_cheats_enabled"] = "disabled";
                else
                    coreSettings["dolphin_cheats_enabled"] = "enabled";

                coreSettings["dolphin_gc_sp1"] = "6";
            }
            else
                coreSettings["dolphin_gc_sp1"] = "255";

            // Wii Controllers
            BindFeature(retroarchConfig, "input_libretro_device_p1", "dolphin_p1_controller", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "dolphin_p2_controller", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p3", "dolphin_p3_controller", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p4", "dolphin_p4_controller", "1");
        }

        private void ConfigureDosboxPure(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "dosbox_pure")
                return;

            coreSettings["dosbox_pure_savestate"] = "on";

            BindFeature(coreSettings, "dosbox_pure_aspect_correction", "dosbox_pure_aspect_correction", "true");
            BindFeature(coreSettings, "dosbox_pure_cga", "cga", "early_auto");
            BindFeature(coreSettings, "dosbox_pure_cpu_core", "dosbox_pure_cpu_core", "auto");
            BindFeature(coreSettings, "dosbox_pure_cpu_type", "dosbox_pure_cpu_type", "auto");
            BindFeature(coreSettings, "dosbox_pure_cycles", "dosbox_pure_cycles", "auto");
            BindBoolFeature(coreSettings, "dosbox_pure_gus", "dosbox_pure_gus", "true", "false");
            BindBoolFeature(coreSettings, "dosbox_pure_tandysound", "dosbox_pure_tandysound", "on", "off");
            BindFeature(coreSettings, "dosbox_pure_hercules", "hercules", "white");
            BindFeature(coreSettings, "dosbox_pure_overscan", "dosbox_pure_overscan", "0");
            BindFeature(coreSettings, "dosbox_pure_machine", "dosbox_pure_machine", "svga");
            BindFeature(coreSettings, "dosbox_pure_memory_size", "dosbox_pure_memory_size", "16");
            BindFeature(coreSettings, "dosbox_pure_menu_time", "menu_time", "5");
            BindFeature(coreSettings, "dosbox_pure_midi", "midi", "scummvm/extra/Roland_SC-55.sf2");
            BindFeature(coreSettings, "dosbox_pure_sblaster_adlib_emu", "dosbox_pure_sblaster_adlib_emu", "default");
            BindFeature(coreSettings, "dosbox_pure_sblaster_adlib_mode", "dosbox_pure_sblaster_adlib_mode", "auto");
            BindFeature(coreSettings, "dosbox_pure_sblaster_conf", "dosbox_sblaster_conf", "A220 I7 D1 H5");
            BindFeature(coreSettings, "dosbox_pure_sblaster_type", "dosbox_pure_sblaster_type", "sb16");
            BindFeature(coreSettings, "dosbox_pure_svga", "dosbox_pure_svga", "svga_s3");
            BindFeature(coreSettings, "dosbox_pure_svgamem", "dosbox_pure_svgamem", "2");
            BindFeature(coreSettings, "dosbox_pure_keyboard_layout", "keyboard_layout", "us");
            BindFeature(coreSettings, "dosbox_pure_force60fps", "dosbox_pure_force60fps", "false");
            BindFeature(coreSettings, "dosbox_pure_perfstats", "dosbox_pure_perfstats", "none");
            BindFeature(coreSettings, "dosbox_pure_conf", "dosbox_pure_conf", "false");
            BindFeature(coreSettings, "dosbox_pure_voodoo", "dosbox_pure_voodoo", "8mb");
            BindFeature(coreSettings, "dosbox_pure_voodoo_perf", "dosbox_pure_voodoo_perf", "4");
            BindFeature(coreSettings, "dosbox_pure_voodoo_scale", "dosbox_pure_voodoo_scale", "1");
            BindBoolFeature(coreSettings, "dosbox_pure_bootos_forcenormal", "dosbox_pure_bootos_forcenormal", "true", "false");
            BindFeature(coreSettings, "dosbox_pure_auto_mapping", "dosbox_pure_auto_mapping", "true");
            BindFeature(coreSettings, "dosbox_pure_bootos_ramdisk", "dosbox_pure_bootos_ramdisk", "false");


            // Controls
            BindFeature(coreSettings, "dosbox_pure_on_screen_keyboard", "dosbox_pure_on_screen_keyboard", "keyboard");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "dos_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "dos_controller2", "1");
        }

        private void ConfigureDoublecherrygb(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "DoubleCherryGB")
                return;

            BindFeature(coreSettings, "dcgb_audio_output", "dcgb_audio_output", "Game Boy #1");
            BindFeature(coreSettings, "dcgb_multiplayer_linked_devive", "dcgb_multiplayer_linked_devive", "auto");
            BindFeature(coreSettings, "dcgb_screen_placement", "dcgb_screen_placement", "splitscreen");

            if (system == "gb2players" || system == "gbc2players")
                BindFeature(coreSettings, "dcgb_emulated_gameboys", "dcgb_emulated_gameboys", "2");
            else
                BindFeature(coreSettings, "dcgb_emulated_gameboys", "dcgb_emulated_gameboys", "1");
        }

        private void ConfigureDRS(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "doukutsu_rs")
                return;

            BindFeature(coreSettings, "d-rs_internal_upscale_factor", "drs_internal_upscale_factor", "2x (CS+, default)");
            BindFeature(coreSettings, "d-rs_screen_ratio", "drs_screen_ratio", "4:3 (original)");
            BindBoolFeature(coreSettings, "d-rs_show_fps", "drs_show_fps", "enabled", "disabled");
        }

        private void ConfigureeasyRPG(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "easyrpg")
                return;

            string biosFolder = Path.Combine(AppConfig.GetFullPath("bios"), "easyrpg-player");
            if (!Directory.Exists(biosFolder))
            {
                try { Directory.CreateDirectory(biosFolder); } catch { }
                File.WriteAllText(Path.Combine(biosFolder, "config.ini"), "");
            }
            else if (!File.Exists(Path.Combine(biosFolder, "config.ini")))
                File.WriteAllText(Path.Combine(biosFolder, "config.ini"), "");
        }

        private void Configureecwolf(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "ecwolf")
                return;

            BindFeature(coreSettings, "ecwolf-resolution", "ecwolf_resolution", "320x200");
            BindFeature(coreSettings, "ecwolf-fps", "ecwolf_fps", "35");
            BindFeature(coreSettings, "ecwolf-palette", "ecwolf_palette", "rgb565");
            BindFeature(coreSettings, "ecwolf-aspect", "ecwolf_ratio", "auto");

            if (SystemConfig.isOptSet("ecwolf_analog_deadzone") && !string.IsNullOrEmpty(SystemConfig["ecwolf_analog_deadzone"]))
            {
                string deadzone = SystemConfig["ecwolf_analog_deadzone"].ToIntegerString() + "%";
                coreSettings["ecwolf-analog-deadzone"] = deadzone;
            }
            else
                coreSettings["ecwolf-analog-deadzone"] = "15%";

            if (SystemConfig.isOptSet("ecwolf_analog_sensitivity") && !string.IsNullOrEmpty(SystemConfig["ecwolf_analog_sensitivity"]))
            {
                string sensitivity = SystemConfig["ecwolf_analog_sensitivity"].ToIntegerString();
                if (sensitivity == "0")
                {
                    coreSettings["ecwolf-analog-move-sensitivity"] = "Off";
                    coreSettings["ecwolf-analog-turn-sensitivity"] = "Off";
                }
                else
                {
                    coreSettings["ecwolf-analog-move-sensitivity"] = sensitivity;
                    coreSettings["ecwolf-analog-turn-sensitivity"] = sensitivity;
                }
            }
            else
            {
                // Core default for moving, slower turning
                coreSettings["ecwolf-analog-move-sensitivity"] = "20";
                coreSettings["ecwolf-analog-turn-sensitivity"] = "10";
            }

            // Mouse turn sensitivity (Off, 1 to 20, core default 10)
            if (SystemConfig.isOptSet("ecwolf_mouse_sensitivity") && !string.IsNullOrEmpty(SystemConfig["ecwolf_mouse_sensitivity"]))
            {
                string mouse = SystemConfig["ecwolf_mouse_sensitivity"].ToIntegerString();
                coreSettings["ecwolf-mouse-turn-sensitivity"] = mouse == "0" ? "Off" : mouse;
            }
            else
                coreSettings["ecwolf-mouse-turn-sensitivity"] = "10";

            BindBoolFeature(coreSettings, "ecwolf-alwaysrun", "ecwolf_run", "enabled", "disabled");

            // Keyboard + mouse: give the whole keyboard to the core (Scroll Lock toggles the hotkeys back) and grab the mouse, the gamepad still works
            if (SystemConfig.getOptBoolean("ecwolf_kbmouse"))
            {
                retroarchConfig["input_auto_game_focus"] = "1";
                retroarchConfig["input_auto_mouse_grab"] = "true";
            }
        }

        private void ConfigureEmuscv(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "emuscv")
                return;

            if (!SystemConfig.isOptSet("emuscv_checkbios"))
                coreSettings["emuscv_checkbios"] = "AUTO";
            else
                BindBoolFeature(coreSettings, "emuscv_checkbios", "emuscv_checkbios", "NO", "YES");

            BindFeature(coreSettings, "emuscv_console", "emuscv_console", "AUTO");
            BindFeature(coreSettings, "emuscv_display", "emuscv_display", "AUTO");
            BindFeature(coreSettings, "emuscv_fps", "emuscv_fps", "AUTO");
            BindFeature(coreSettings, "emuscv_langage", "emuscv_langage", "AUTO");
            BindFeature(coreSettings, "emuscv_palette", "emuscv_palette", "AUTO");
            BindFeature(coreSettings, "emuscv_pixelaspect", "emuscv_pixelaspect", "AUTO");
            BindFeature(coreSettings, "emuscv_resolution", "emuscv_resolution", "AUTO");
        }

        private void ConfigureEp128(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "ep128emu_core")
                return;

            BindBoolFeature(coreSettings, "ep128emu_useh", "ep128emu_useh", "1", "0");

            // Controller type
            BindFeature(retroarchConfig, "input_libretro_device_p1", "ep128_controller1", "513");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "ep128_controller2", "513");
        }

        private void ConfigureFake08(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fake08")
                return;

            string rom = SystemConfig["rom"];
            if (Path.GetExtension(rom).ToLowerInvariant() == ".png")
                retroarchConfig["builtin_imageviewer_enable"] = "false";
        }

        private void ConfigureFbalpha(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fbalpha")
                return;

            // Free Play
            string rom = SystemConfig["rom"];
            string gameName = Path.GetFileNameWithoutExtension(rom);

            if (SystemConfig.isOptSet("fbalpha_freeplay") && SystemConfig.getOptBoolean("fbalpha_freeplay"))
                coreSettings["fba-dipswitch-" + gameName + "-Free_play"] = "On";
            else if (SystemConfig.isOptSet("fbalpha_freeplay") && !SystemConfig.getOptBoolean("fbalpha_freeplay"))
                coreSettings["fba-dipswitch-" + gameName + "-Free_play"] = "Off";
            else if (coreSettings["fba-dipswitch-" + gameName + "-Free_play"] != null)
                coreSettings["fba-dipswitch-" + gameName + "-Free_play"] = "(Default) Off";

            BindBoolFeature(coreSettings, "fba-vertical-mode", "fba_vertical_mode", "enabled", "disabled");
            BindFeature(coreSettings, "fba-diagnostic-input", "fba_diagkey", "None");
            BindBoolFeatureOn(coreSettings, "fba-hiscores", "fba_highscore", "enabled", "disabled");
            BindFeature(coreSettings, "fba-samplerate", "fba_samplerate", "44100");
            BindFeatureSlider(coreSettings, "fba-cpu-speed-adjust", "fba_cpu_overclock", "100");
            BindFeatureSlider(coreSettings, "fba-frameskip", "fba_frame_skipping", "0");
            BindFeature(coreSettings, "fba-neogeo-mode", "fba_neogeo_mode", "UNIBIOS");

            // Crosshair
            if (SystemConfig.isOptSet("fbneo-lightgun-hide-crosshair") && SystemConfig.getOptBoolean("fbneo-lightgun-hide-crosshair"))
            {
                coreSettings["fbneo-lightgun-crosshair-emulation"] = "always show";
                coreSettings["fbneo-lightgun-hide-crosshair"] = "disabled";
            }
            else
            {
                coreSettings["fbneo-lightgun-crosshair-emulation"] = "always hide";
                coreSettings["fbneo-lightgun-hide-crosshair"] = "enabled";
            }

            // Controls
            if (SystemConfig.isOptSet("fba_controller") && !string.IsNullOrEmpty(SystemConfig["fba_controller"]))
            {
                for (int i = 1; i < 3; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["fba_controller"];
                }
            }
            else
            {
                for (int i = 1; i < 3; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            SetupLightGuns(retroarchConfig, "4", core);
        }

        private void ConfigureFbalpha2012(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fbalpha2012")
                return;

            string rom = SystemConfig["rom"];
            string gameName = Path.GetFileNameWithoutExtension(rom);

            BindBoolFeature(coreSettings, "fbneo-vertical-mode", "fba2012_vertical_mode", "enabled", "disabled");
            BindFeature(coreSettings, "fbneo-diagnostic-input", "fba2012_diagkey", "None");
            BindFeatureSlider(coreSettings, "fbneo-frameskip", "fba2012_frame_skipping", "0");
            BindFeatureSlider(coreSettings, "fbneo-cpu-speed-adjust", "fba2012_cpu_overclock", "100");
            BindFeature(coreSettings, "fbneo-neogeo-mode", "fba2012_neogeo_mode", "UNIBIOS");
            BindBoolFeatureOn(coreSettings, "fbneo-hiscores", "fba2012_hiscore", "enabled", "disabled");
            BindFeature(coreSettings, "fbneo-samplerate", "fba2012_samplerate", "44100");

            CopyFbaHiscoreDat(Path.Combine(AppConfig.GetFullPath("saves"), system));

            // Dip Switches
            if (SystemConfig.isOptSet("fbalpha2012_freeplay") && SystemConfig.getOptBoolean("fbalpha2012_freeplay"))
                coreSettings["fbalpha2012_dipswitch_" + gameName + "_Free_play"] = "On";
            else if (SystemConfig.isOptSet("fbalpha2012_freeplay") && !SystemConfig.getOptBoolean("fbalpha2012_freeplay"))
                coreSettings["fbalpha2012_dipswitch_" + gameName + "_Free_play"] = "Off";
            else if (coreSettings["fbalpha2012_dipswitch_" + gameName + "_Free_play"] != null)
                coreSettings["fbalpha2012_dipswitch_" + gameName + "_Free_play"] = "(Default) Off";

            // Crosshair
            if (SystemConfig.isOptSet("fbneo-lightgun-hide-crosshair") && SystemConfig.getOptBoolean("fbneo-lightgun-hide-crosshair"))
            {
                coreSettings["fbneo-lightgun-crosshair-emulation"] = "always show";
                coreSettings["fbneo-lightgun-hide-crosshair"] = "disabled";
            }
            else
            {
                coreSettings["fbneo-lightgun-crosshair-emulation"] = "always hide";
                coreSettings["fbneo-lightgun-hide-crosshair"] = "enabled";
            }

            // Controllers
            if (SystemConfig.isOptSet("fba2012_controller") && !string.IsNullOrEmpty(SystemConfig["fba2012_controller"]))
            {
                for (int i = 1; i < 3; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["fba2012_controller"];
                }
            }
            else
            {
                for (int i = 1; i < 3; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            SetupLightGuns(retroarchConfig, "4", core);
        }

        private void ConfigureFbalpha2012Neogeo(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fbalpha2012_neogeo")
                return;

            string rom = SystemConfig["rom"];
            string gameName = Path.GetFileNameWithoutExtension(rom);

            BindFeature(coreSettings, "fbalpha2012_neogeo_diagnostic_input", "fba2012ng_diagkey", "None");
            BindBoolFeature(coreSettings, "fbalpha2012_neogeo_frameskip", "fbalpha2012_neogeo_frameskip", "Auto", "disabled");
            BindFeatureSlider(coreSettings, "fbalpha2012_neogeo_cpu_speed_adjust", "fbalpha2012_neogeo_cpu_speed_adjust", "100");
            BindFeature(coreSettings, "fbalpha2012_neogeo_neogeo_mode", "fba2012ng_neogeo_mode", "UNIBIOS");

            // Dip Switches
            if (SystemConfig.isOptSet("fbalpha2012ng_freeplay") && SystemConfig.getOptBoolean("fbalpha2012ng_freeplay"))
                coreSettings["fbalpha2012_neogeo_dipswitch_" + gameName + "_Free_play"] = "On";
            else if (SystemConfig.isOptSet("fbalpha2012ng_freeplay") && !SystemConfig.getOptBoolean("fbalpha2012ng_freeplay"))
                coreSettings["fbalpha2012_neogeo_dipswitch_" + gameName + "_Free_play"] = "Off";
            else if (coreSettings["fbalpha2012_neogeo_dipswitch_" + gameName + "_Free_play"] != null)
                coreSettings["fbalpha2012_neogeo_dipswitch_" + gameName + "_Free_play"] = "(Default) Off";

            // Low Pass Filter
            if (Features.IsSupported("fbalpha2012_neogeo_lowpass_filter"))
            {
                if (SystemConfig.isOptSet("fbalpha2012_neogeo_lowpass_filter") && SystemConfig["fbalpha2012_neogeo_lowpass_filter"].ToIntegerString() != "0")
                {
                    coreSettings["fbalpha2012_neogeo_lowpass_filter"] = "enabled";
                    coreSettings["fbalpha2012_neogeo_lowpass_range"] = SystemConfig["fbalpha2012_neogeo_lowpass_filter"].ToIntegerString();
                }
                else
                {
                    coreSettings["fbalpha2012_neogeo_lowpass_filter"] = "disabled";
                    coreSettings["fbalpha2012_neogeo_lowpass_range"] = "60";
                }
            }

            // Controllers
            if (SystemConfig.isOptSet("fba2012_neogeo_control") && !string.IsNullOrEmpty(SystemConfig["fba2012_neogeo_control"]))
            {
                for (int i = 1; i < 3; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["fba2012_neogeo_control"];
                }
            }
            else
            {
                for (int i = 1; i < 3; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }
        }

        private void ConfigureFbalphaCPS1(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fbalpha2012_cps1")
                return;

            coreSettings["fba2012cps1_aspect"] = "DAR";

            BindBoolFeatureOn(coreSettings, "fba2012cps1_auto_rotate", "fba2012cps1_auto_rotate", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "fba2012cps1_cpu_speed_adjust", "fba2012cps1_cpu_speed_adjust", "100");
            BindBoolFeatureOn(coreSettings, "fba2012cps1_hiscores", "fba2012cps1_hiscores", "enabled", "disabled");
            BindBoolFeature(coreSettings, "fba2012cps1_frameskip", "fba2012cps1_frameskip", "auto", "disabled");

            // Only read while playing (opens the service menu when switched on) : always off at launch
            coreSettings["fba2012cps1_diagnostics"] = "disabled";

            CopyFbaHiscoreDat(Path.Combine(AppConfig.GetFullPath("bios"), "fbalpha2012"));

            // Low Pass Filter
            if (Features.IsSupported("fba2012cps1_lowpass_range"))
            {
                if (SystemConfig.isOptSet("fba2012cps1_lowpass_range") && SystemConfig["fba2012cps1_lowpass_range"].ToIntegerString() != "0")
                {
                    coreSettings["fba2012cps1_lowpass_filter"] = "enabled";
                    coreSettings["fba2012cps1_lowpass_range"] = SystemConfig["fba2012cps1_lowpass_range"].ToIntegerString();
                }
                else
                {
                    coreSettings["fba2012cps1_lowpass_filter"] = "disabled";
                    coreSettings["fba2012cps1_lowpass_range"] = "60";
                }
            }
        }

        private void ConfigureFbalphaCPS2(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fbalpha2012_cps2")
                return;

            coreSettings["fba2012cps2_aspect"] = "DAR";

            BindBoolFeatureOn(coreSettings, "fba2012cps2_auto_rotate", "fba2012cps2_auto_rotate", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "fba2012cps2_cpu_speed_adjust", "fba2012cps2_cpu_speed_adjust", "100");
            BindBoolFeatureOn(coreSettings, "fba2012cps2_hiscores", "fba2012cps2_hiscores", "enabled", "disabled");
            BindBoolFeature(coreSettings, "fba2012cps2_frameskip", "fba2012cps2_frameskip", "auto", "disabled");

            // Low Pass Filter
            if (Features.IsSupported("fba2012cps2_lowpass_range"))
            {
                if (SystemConfig.isOptSet("fba2012cps2_lowpass_range") && SystemConfig["fba2012cps2_lowpass_range"].ToIntegerString() != "0")
                {
                    coreSettings["fba2012cps2_lowpass_filter"] = "enabled";
                    coreSettings["fba2012cps2_lowpass_range"] = SystemConfig["fba2012cps2_lowpass_range"].ToIntegerString();
                }
                else
                {
                    coreSettings["fba2012cps2_lowpass_filter"] = "disabled";
                    coreSettings["fba2012cps2_lowpass_range"] = "60";
                }
            }

            BindFeature(coreSettings, "fba2012cps2_controls", "fba2012cps2_controls", "gamepad");

            CopyFbaHiscoreDat(Path.Combine(AppConfig.GetFullPath("bios"), "fbalpha2012"));
        }

        private void ConfigureFbalphaCPS3(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fbalpha2012_cps3")
                return;

            coreSettings["fbalpha2012_cps3_aspect"] = "DAR";

            BindFeatureSlider(coreSettings, "fbalpha2012_cps3_cpu_speed_adjust", "fbalpha2012_cps3_cpu_speed_adjust", "100");
            BindBoolFeatureOn(coreSettings, "fbalpha2012_cps3_hiscores", "fbalpha2012_cps3_hiscores", "enabled", "disabled");
            BindFeature(coreSettings, "fbalpha2012_cps3_controls_p1", "fbalpha2012_cps3_controls_p1", "gamepad");
            BindFeature(coreSettings, "fbalpha2012_cps3_controls_p2", "fbalpha2012_cps3_controls_p2", "gamepad");
            BindFeature(coreSettings, "fbalpha2012_cps3_lr_controls_p1", "fbalpha2012_cps3_lr_controls_p1", "normal");
            BindFeature(coreSettings, "fbalpha2012_cps3_lr_controls_p2", "fbalpha2012_cps3_lr_controls_p2", "normal");
            BindFeature(coreSettings, "fbalpha2012_cps3_diagnostic_input", "fbalpha2012_cps3_diagnostic_input", "None");
            BindFeatureSlider(coreSettings, "fbalpha2012_cps3_frameskip", "fbalpha2012_cps3_frameskip", "0");
            BindFeature(coreSettings, "fbalpha2012_cps3_samplerate", "fbalpha2012_cps3_samplerate", "44100");

            CopyFbaHiscoreDat(Path.Combine(AppConfig.GetFullPath("saves"), system));
        }

        // FB Alpha 2012 cores read hiscore.dat from their own folder : copy the one shipped in bios\fba
        private void CopyFbaHiscoreDat(string targetFolder)
        {
            string hiscoreDat = Path.Combine(AppConfig.GetFullPath("bios"), "fba", "hiscore.dat");
            string hiscoreTarget = Path.Combine(targetFolder, "hiscore.dat");

            if (!File.Exists(hiscoreDat) || (File.Exists(hiscoreTarget) && File.GetLastWriteTimeUtc(hiscoreDat) <= File.GetLastWriteTimeUtc(hiscoreTarget)))
                return;

            try
            {
                Directory.CreateDirectory(targetFolder);
                File.Copy(hiscoreDat, hiscoreTarget, true);
            }
            catch { }
        }

        private void ConfigureFbneo(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fbneo")
                return;

            string rom = SystemConfig["rom"];
            string gameName = Path.GetFileNameWithoutExtension(rom);

            // RetroAchievements hardcore refuses the Universe BIOS, patched romsets and an underclocked CPU
            bool hardcore = Features.IsSupported("cheevos") && SystemConfig.getOptBoolean("retroachievements") && SystemConfig.getOptBoolean("retroachievements.hardcore");

            coreSettings["fbneo-allow-depth-32"] = "enabled";
            coreSettings["fbneo-memcard-mode"] = "per-game";
            coreSettings["fbneo-fm-interpolation"] = "4-point 3rd order";
            coreSettings["fbneo-sample-interpolation"] = "4-point 3rd order";

            BindFeature(coreSettings, "fbneo-neogeo-mode", "fbneo_neogeo_mode", hardcore ? "DIPSWITCH" : "UNIBIOS");
            BindFeature(coreSettings, "fbneo-vertical-mode", "fbneo-vertical-mode", "disabled");
            BindFeature(coreSettings, "fbneo-diagnostic-input", "fbneo_diagkey", "Start + L + R");

            if (SystemConfig.isOptSet("fbneo_cpu_overclock") && !string.IsNullOrEmpty(SystemConfig["fbneo_cpu_overclock"]))
                coreSettings["fbneo-cpu-speed-adjust"] = SystemConfig["fbneo_cpu_overclock"].ToIntegerString() + "%";
            else
                coreSettings["fbneo-cpu-speed-adjust"] = "100%";

            BindFeature(coreSettings, "fbneo-samplerate", "fbneo_samplerate", "44100");
            BindBoolFeature(coreSettings, "fbneo-lowpass-filter", "fbneo_lowpass_filter", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "fbneo-hiscores", "fbneo_hiscore", "enabled", "disabled");
            BindBoolFeature(coreSettings, "fbneo-force-60hz", "fbneo_force60hz", "enabled", "disabled");
            BindFeature(coreSettings, "fbneo-resolution", "fbneo_resolution", "640x480");

            if (SystemConfig.isOptSet("fbneo_analog_speed") && !string.IsNullOrEmpty(SystemConfig["fbneo_analog_speed"]))
                coreSettings["fbneo-analog-speed"] = SystemConfig["fbneo_analog_speed"].ToIntegerString() + "%";
            else
                coreSettings["fbneo-analog-speed"] = "100%";

            // Frameskip
            if (SystemConfig.isOptSet("fbneo_frameskip") && SystemConfig["fbneo_frameskip"] == "auto")
                coreSettings["fbneo-frameskip-type"] = "Auto";
            else if (SystemConfig.isOptSet("fbneo_frameskip") && !string.IsNullOrEmpty(SystemConfig["fbneo_frameskip"]))
            {
                coreSettings["fbneo-frameskip-type"] = "Fixed";
                coreSettings["fbneo-fixed-frameskip"] = SystemConfig["fbneo_frameskip"];
            }
            else
                coreSettings["fbneo-frameskip-type"] = "disabled";

            // Retroachievements
            coreSettings["fbneo-allow-patched-romsets"] = hardcore ? "disabled" : "enabled";

            // Dispwitches
            if (SystemConfig.isOptSet("fbneo_freeplay") && SystemConfig.getOptBoolean("fbneo_freeplay"))
                coreSettings["fbneo-dipswitch-" + gameName + "-Free_Play"] = "On";
            else if (SystemConfig.isOptSet("fbneo_freeplay") && !SystemConfig.getOptBoolean("fbneo_freeplay"))
                coreSettings["fbneo-dipswitch-" + gameName + "-Free_Play"] = "Off";
            else
                coreSettings["fbneo-dipswitch-" + gameName + "-Free_Play"] = "Off";

            // Crosshair
            if (SystemConfig.isOptSet("fbneo-lightgun-hide-crosshair") && SystemConfig.getOptBoolean("fbneo-lightgun-hide-crosshair"))
                coreSettings["fbneo-lightgun-crosshair-emulation"] = "always show";
            else if (SystemConfig.isOptSet("fbneo-lightgun-hide-crosshair") && !SystemConfig.getOptBoolean("fbneo-lightgun-hide-crosshair"))
                coreSettings["fbneo-lightgun-crosshair-emulation"] = "always hide";
            else
                coreSettings["fbneo-lightgun-crosshair-emulation"] = "hide with lightgun device";

            // Set ratio to 22 if game is vertical
            var romInfo = MameGameInfo.GetGameInfo(Path.GetFileNameWithoutExtension(rom));
            if (romInfo != null && romInfo.Vertical && !SystemConfig.isOptSet("ratio"))
            {
                retroarchConfig["aspect_ratio_index"] = ratioIndexes.IndexOf("core").ToString();
                retroarchConfig["video_allow_rotate"] = "true";
            }
            
            // Controls
            if (SystemConfig.isOptSet("fbneo_controller") && !string.IsNullOrEmpty(SystemConfig["fbneo_controller"]))
            {
                for (int i = 1; i < 3; i++)
                {
                    if (SystemConfig["fbneo_controller"].StartsWith("custom_"))
                        retroarchConfig["input_libretro_device_p" + i] = "1";
                    else
                        retroarchConfig["input_libretro_device_p" + i] = SystemConfig["fbneo_controller"];
                }
            }
            else
            {
                for (int i = 1; i < 3; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            SetupLightGuns(retroarchConfig, "4", core);
        }

        private void ConfigureFCEumm(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fceumm")
                return;

            // Cropping
            if (SystemConfig.isOptSet("fceumm_overscan_pixels_sides") && !string.IsNullOrEmpty(SystemConfig["fceumm_overscan_pixels_sides"]))
            {
                string cropsides = SystemConfig["fceumm_overscan_pixels_sides"].ToIntegerString();
                coreSettings["fceumm_overscan_h_left"] = cropsides;
                coreSettings["fceumm_overscan_h_right"] = cropsides;
            }
            else
            {
                coreSettings["fceumm_overscan_h_left"] = "0";
                coreSettings["fceumm_overscan_h_right"] = "0";
            }

            if (SystemConfig.isOptSet("fceumm_overscan_pixels_topdown") && !string.IsNullOrEmpty(SystemConfig["fceumm_overscan_pixels_topdown"]))
            {
                string croptopdown = SystemConfig["fceumm_overscan_pixels_topdown"].ToIntegerString();
                coreSettings["fceumm_overscan_v_bottom"] = croptopdown;
                coreSettings["fceumm_overscan_v_top"] = croptopdown;
            }
            else
            {
                coreSettings["fceumm_overscan_v_bottom"] = "8";
                coreSettings["fceumm_overscan_v_top"] = "8";
            }

            BindFeature(coreSettings, "fceumm_region", "fceumm_region", "Auto");
            BindFeature(coreSettings, "fceumm_aspect", "fceumm_aspect", "8:7 PAR");
            BindBoolFeature(coreSettings, "fceumm_turbo_enable", "nes_turbo_enable", "Both", "None");
            BindFeature(coreSettings, "fceumm_palette", "fceumm_palette", "default");
            BindFeature(coreSettings, "fceumm_ntsc_filter", "fceumm_ntsc_filter", "disabled");
            BindFeature(coreSettings, "fceumm_sndquality", "fceumm_sndquality", "Low");
            BindFeature(coreSettings, "fceumm_overclocking", "fceumm_overclocking", "disabled");
            BindBoolFeature(coreSettings, "fceumm_nospritelimit", "fceumm_nospritelimit", "enabled", "disabled");
            BindBoolFeature(coreSettings, "fceumm_game_genie", "fceumm_game_genie", "enabled", "disabled");
            BindFeature(coreSettings, "fceumm_ramstate", "fceumm_ramstate", "fill $ff");
            BindBoolFeatureOn(coreSettings, "fceumm_hdpacks", "fceumm_hdpacks", "enabled", "disabled");

            BindBoolFeature(coreSettings, "fceumm_sndlowpass", "fceumm_sndlowpass", "enabled", "disabled");
            BindBoolFeature(coreSettings, "fceumm_removetrianglenoise", "fceumm_removetrianglenoise", "enabled", "disabled");
            BindBoolFeature(coreSettings, "fceumm_reducedmcpopping", "fceumm_reducedmcpopping", "enabled", "disabled");
            BindBoolFeature(coreSettings, "fceumm_swapduty", "fceumm_swapduty", "enabled", "disabled");
            BindFeature(coreSettings, "fceumm_sndrate_hint", "fceumm_sndrate_hint", "Auto");

            // Controls
            BindFeature(coreSettings, "fceumm_turbo_delay", "fceumm_turbo_delay", "3");
            BindBoolFeature(coreSettings, "fceumm_show_crosshair", "fceumm_show_crosshair", "enabled", "disabled");
            BindFeature(coreSettings, "fceumm_zapper_mode", "gun_input", "clightgun");
            BindFeatureSlider(coreSettings, "fceumm_zapper_tolerance", "fceumm_zapper_tolerance", "6");
            BindBoolFeature(coreSettings, "fceumm_zapper_trigger", "fceumm_zapper_trigger", "enabled", "disabled");
            BindBoolFeature(coreSettings, "fceumm_zapper_sensor", "fceumm_zapper_sensor", "enabled", "disabled");

            // MULTI-TAP for 4 players: Four Score (ntsc, or legacy "on") or Famicom 4-player adapter
            // The Famicom adapter (769) disables the Four Score in the core, so only set it when asked
            string fceummAdapter = SystemConfig["fceumm_multitap"];
            if (fceummAdapter == "ntsc" || fceummAdapter == "famicom" || SystemConfig.getOptBoolean("fceumm_multitap"))
            {
                retroarchConfig["input_libretro_device_p3"] = "513";
                retroarchConfig["input_libretro_device_p4"] = "513";
                if (fceummAdapter == "famicom")
                    retroarchConfig["input_libretro_device_p5"] = "769";
                retroarchConfig["input_max_users"] = "8";
            }

            SetupLightGuns(retroarchConfig, "258", core, 2);
        }

        private void ConfigureFlycast(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "flycast")
                return;

            if (system == "dreamcast" || system == "dc")
                FlycastGenerator.SyncVMUFiles();

            coreSettings["reicast_show_lightgun_settings"] = "enabled";
            BindBoolFeatureOn(coreSettings, "reicast_network_output", "reicast_network_output", "enabled", "disabled"); // Outputs on TCP 8000 (MameHooker...)

            BindBoolFeature(coreSettings, "reicast_widescreen_hack", "widescreen_hack", "enabled", "disabled");
            BindBoolFeature(coreSettings, "reicast_widescreen_cheats", "widescreen_cheats", "enabled", "disabled");
            BindBoolFeature(coreSettings, "reicast_screen_rotation", "reicast_screen_rotation", "vertical", "horizontal");

            if (SystemConfig["widescreen_hack"] == "enabled")
            {
                retroarchConfig["aspect_ratio_index"] = "1";
                SystemConfig["bezel"] = "none";
            }

            BindFeature(coreSettings, "reicast_texture_filtering", "reicast_texture_filtering", "0");
            BindFeature(coreSettings, "reicast_anisotropic_filtering", "anisotropic_filtering", "4");
            BindFeatureSlider(coreSettings, "reicast_texupscale", "texture_upscaling", "1");
            BindFeature(coreSettings, "reicast_cable_type", "cable_type", "TV (Composite)");
            BindFeature(coreSettings, "reicast_broadcast", "reicast_broadcast", "NTSC");
            BindFeature(coreSettings, "reicast_internal_resolution", "internal_resolution", "640x480");
            BindBoolFeatureOn(coreSettings, "reicast_force_freeplay", "reicast_force_freeplay", "enabled", "disabled");

            // NAOMI / Atomiswave Test / Service, L3 / R3 swapped in Libretro.Controllers
            coreSettings["reicast_allow_service_buttons"] = system != "dreamcast" && ArcadeTestService("reicast_allow_service_buttons") ? "enabled" : "disabled";

            BindBoolFeature(coreSettings, "reicast_hle_bios", "reicast_hle_bios", "enabled", "disabled");
            BindFeature(coreSettings, "reicast_per_content_vmus", "reicast_per_content_vmus", "disabled");
            BindFeature(coreSettings, "reicast_language", "reicast_language", "English");
            BindFeature(coreSettings, "reicast_region", "reicast_region", "Default");
            BindBoolFeature(coreSettings, "reicast_custom_textures", "reicast_custom_textures", "enabled", "disabled");
            BindFeature(coreSettings, "reicast_alpha_sorting", "reicast_alpha_sorting", "per-triangle (normal)");
            BindBoolFeature(coreSettings, "reicast_enable_rttb", "reicast_enable_rttb", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "reicast_mipmapping", "reicast_mipmapping", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "reicast_enable_dsp", "reicast_enable_dsp", "enabled", "disabled");
            BindBoolFeature(coreSettings, "reicast_pvr2_filtering", "reicast_pvr2_filtering", "enabled", "disabled");
            BindBoolFeature(coreSettings, "reicast_fog", "reicast_fog", "disabled", "enabled");
            BindBoolFeature(coreSettings, "reicast_digital_triggers", "reicast_digital_triggers", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "reicast_threaded_rendering", "reicast_threaded_rendering", "enabled", "disabled");
            BindBoolFeature(coreSettings, "reicast_volume_modifier_enable", "reicast_volume_modifier_enable", "disabled", "enabled");
            BindFeature(coreSettings, "reicast_texupscale_max_filtered_texture_size", "reicast_texupscale_max_filtered_texture_size", "256");
            BindBoolFeature(coreSettings, "reicast_emulate_framebuffer", "reicast_emulate_framebuffer", "enabled", "disabled");
            BindBoolFeature(coreSettings, "reicast_native_depth_interpolation", "reicast_native_depth_interpolation", "enabled", "disabled");
            BindBoolFeature(coreSettings, "reicast_dc_32mb_mod", "reicast_dc_32mb_mod", "enabled", "disabled");
            BindBoolFeature(coreSettings, "reicast_gdrom_fast_loading", "reicast_gdrom_fast_loading", "enabled", "disabled");
            BindBoolFeature(coreSettings, "reicast_vmu_sound", "reicast_vmu_sound", "enabled", "disabled");

            // Player 1 VMU screen overlay, the feature value is the position
            if (SystemConfig.isOptSet("reicast_vmu1_screen") && !string.IsNullOrEmpty(SystemConfig["reicast_vmu1_screen"]))
            {
                coreSettings["reicast_vmu1_screen_display"] = "enabled";
                coreSettings["reicast_vmu1_screen_position"] = SystemConfig["reicast_vmu1_screen"];
            }
            else
                coreSettings["reicast_vmu1_screen_display"] = "disabled";

            if (SystemConfig.isOptSet("reicast_frame_skipping") && SystemConfig["reicast_frame_skipping"].ToIntegerString() != "0")
            {
                coreSettings["reicast_frame_skipping"] = SystemConfig["reicast_frame_skipping"].ToIntegerString();
                coreSettings["reicast_threaded_rendering"] = "enabled";
                coreSettings["reicast_auto_skip_frame"] = "some";
            }
            else
            {
                coreSettings["reicast_frame_skipping"] = "disabled";
                coreSettings["reicast_auto_skip_frame"] = "disabled";
            }

            // Controls
            if (SystemConfig.isOptSet("reicast_trigger_deadzone") && !string.IsNullOrEmpty(SystemConfig["reicast_trigger_deadzone"]))
                coreSettings["reicast_trigger_deadzone"] = SystemConfig["reicast_trigger_deadzone"].ToIntegerString() + "%";
            else
                coreSettings["reicast_trigger_deadzone"] = "0%";

            if (SystemConfig.isOptSet("reicast_analog_stick_deadzone") && !string.IsNullOrEmpty(SystemConfig["reicast_analog_stick_deadzone"]))
                coreSettings["reicast_analog_stick_deadzone"] = SystemConfig["reicast_analog_stick_deadzone"].ToIntegerString() + "%";
            else
                coreSettings["reicast_analog_stick_deadzone"] = "15%";

            if (SystemConfig.isOptSet("flycast_controller") && !string.IsNullOrEmpty(SystemConfig["flycast_controller"]))
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["flycast_controller"];
                }
            }
            else
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            BindFeature(coreSettings, "reicast_lightgun1_crosshair", "reicast_lightgun1_crosshair", "disabled");
            BindFeature(coreSettings, "reicast_lightgun2_crosshair", "reicast_lightgun2_crosshair", "disabled");

            for (int i = 1; i < 5; i++)
            {
                coreSettings["reicast_device_port" + i + "_slot1"] = "VMU";
                coreSettings["reicast_device_port" + i + "_slot2"] = "Purupuru";
            }

            SetupLightGuns(retroarchConfig, "4", core);

            // Disable "enter" for player 2 in case of guns and 1 joystick connected (as this generate a conflict on ENTER key between player 2 and gun action)
            if (Program.Controllers.Count > 1 && Program.Controllers[1].IsKeyboard && SystemConfig.getOptBoolean("use_guns") && SystemConfig["flycast_controller"] != "4")
            {
                retroarchConfig["input_player2_start"] = "";
            }

            SetupWheels(retroarchConfig, "2049", "1", core);
        }

        private void ConfigureFreej2me(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "freej2me")
                return;

            BindFeature(coreSettings, "freej2me_resolution", "freej2me_resolution", "240x320");
            BindFeature(coreSettings, "freej2me_rotate", "freej2me_rotate", "0");
            BindBoolFeature(coreSettings, "freej2me_analogasentirekeypad", "freej2me_analogasentirekeypad", "on", "off");
        }

        private void ConfigureFrodo(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "frodo")
                return;

            BindFeature(coreSettings, "frodo_resolution", "frodo_resolution", "384x288");
        }

        private void ConfigureFuse(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "fuse")
                return;

            coreSettings["fuse_auto_load"] = "enabled";
            coreSettings["fuse_fast_load"] = "enabled";

            BindFeature(coreSettings, "fuse_machine", "fuse_machine", "Spectrum 128K");

            // Player 1 controller - sinclair 1 controller used as default as used by most games
            BindFeature(retroarchConfig, "input_libretro_device_p1", "zx_controller1", "513");

            // Player 2 controller - sinclair 2 as default
            BindFeature(retroarchConfig, "input_libretro_device_p2", "zx_controller2", "513");

            // If using keyboard only option, disable controllers and use keyboard as device_p3 as stated in libretro core documentation
            // 3 options : keyboard only (disables joysticks), joysticks only (disables keyboard) or keyboard + joysticks (add keyboard as p3)
            if (Features.IsSupported("zx_control_type"))
            {
                switch (SystemConfig["zx_control_type"])
                {
                    case "1": // Joystick only
                        retroarchConfig["input_libretro_device_p3"] = "0";
                        break;
                    case "2": // Keyboard only
                        retroarchConfig["input_libretro_device_p1"] = "0";
                        retroarchConfig["input_libretro_device_p2"] = "0";
                        retroarchConfig["input_libretro_device_p3"] = "259";
                        break;
                    default: // Keyboard + joysticks
                        retroarchConfig["input_libretro_device_p3"] = "259";
                        break;
                }
            }
        }

        private void ConfigureGambatte(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "gambatte")
                return;

            coreSettings["gambatte_gbc_color_correction_mode"] = "accurate";
            BindFeature(coreSettings, "gambatte_gbc_color_correction", "gambatte_gbc_color_correction", "GBC only");
            coreSettings["gambatte_up_down_allowed"] = "disabled";

            if (system == "gb")
                coreSettings["gambatte_gb_hwmode"] = "GB";
            else if (system == "gbc")
                coreSettings["gambatte_gb_hwmode"] = "GBC";
            else if (system == "sgb")
                coreSettings["gambatte_gb_hwmode"] = "Auto";

            if (SystemConfig.isOptSet("gambatte_gb_hwmode") && !string.IsNullOrEmpty(SystemConfig["gambatte_gb_hwmode"]))
                coreSettings["gambatte_gb_hwmode"] = SystemConfig["gambatte_gb_hwmode"];

            BindBoolFeatureOn(coreSettings, "gambatte_gb_bootloader", "gambatte_gb_bootloader", "enabled", "disabled");
            BindFeature(coreSettings, "gambatte_mix_frames", "gambatte_mix_frames", "lcd_ghosting");
            BindFeature(coreSettings, "gambatte_gb_colorization", "gambatte_gb_colorization", "disabled");

            if (SystemConfig.isOptSet("gambatte_gb_internal_palette") && !string.IsNullOrEmpty(SystemConfig["gambatte_gb_internal_palette"]))
            {
                string palette = SystemConfig["gambatte_gb_internal_palette"];
                coreSettings["gambatte_gb_colorization"] = "internal";

                if (palette.StartsWith("TWB64"))
                {
                    var firstSplit = palette.Split(new[] { ' ' }, 2);
                    var secondSplit = firstSplit[1].Split(new string[] { " - " }, 2, StringSplitOptions.None);
                    if (int.TryParse(secondSplit[0], out int result))
                    {
                        if (result < 101)
                        {
                            coreSettings["gambatte_gb_internal_palette"] = "TWB64 - Pack 1";
                            coreSettings["gambatte_gb_palette_twb64_1"] = palette;
                        }
                        else if (result < 201)
                        {
                            coreSettings["gambatte_gb_internal_palette"] = "TWB64 - Pack 2";
                            coreSettings["gambatte_gb_palette_twb64_2"] = palette;
                        }
                        else if (result < 301)
                        {
                            coreSettings["gambatte_gb_internal_palette"] = "TWB64 - Pack 3";
                            coreSettings["gambatte_gb_palette_twb64_3"] = palette;
                        }
                    }
                    
                }
                else if (palette.StartsWith("Pixel"))
                {
                    coreSettings["gambatte_gb_internal_palette"] = "PixelShift - Pack 1";
                    coreSettings["gambatte_gb_palette_pixelshift_1"] = palette;
                }

                else
                    coreSettings["gambatte_gb_internal_palette"] = palette;

            }
            
            if (SystemConfig["gambatte_gb_colorization"] == "automatic")
                coreSettings["gambatte_gb_colorization"] = "auto";
        }

        private void ConfigureGearboy(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "gearboy")
                return;

            BindFeature(coreSettings, "gearboy_model", "gearboy_model", "Auto");
            BindFeature(coreSettings, "gearboy_palette", "gearboy_palette", "Original");
            BindBoolFeature(coreSettings, "gearboy_color_correction", "gearboy_color_correction", "Enabled", "Disabled");
            BindBoolFeature(coreSettings, "gearboy_no_sprite_limit", "gearboy_no_sprite_limit", "Enabled", "Disabled");
            BindFeature(coreSettings, "gearboy_tilt_source", "gearboy_tilt_source", "Analog Stick");

            // Super Game Boy mode only in the sgb system, for every game (uses SGB1.sfc or SGB2.sfc when present)
            bool sgb = (system == "sgb");
            coreSettings["gearboy_sgb"] = sgb ? "Enabled" : "Disabled";
            coreSettings["gearboy_sgb_all_games"] = sgb ? "Enabled" : "Disabled";
            BindBoolFeatureOn(coreSettings, "gearboy_sgb_border", "gearboy_sgb_border", "Enabled", "Disabled");

            // Boot ROMs: the core reads dmg_boot.bin / cgb_boot.bin, reuse gb_bios.bin / gbc_bios.bin when only those are present
            bool bootrom = SystemConfig.getOptBoolean("gearboy_bootrom");
            coreSettings["gearboy_bootrom_dmg"] = bootrom ? "Enabled" : "Disabled";
            coreSettings["gearboy_bootrom_gbc"] = bootrom ? "Enabled" : "Disabled";

            string biosPath = AppConfig.GetFullPath("bios");
            if (bootrom && !string.IsNullOrEmpty(biosPath))
            {
                var bootRoms = new Dictionary<string, string>() { { "dmg_boot.bin", "gb_bios.bin" }, { "cgb_boot.bin", "gbc_bios.bin" } };
                foreach (var boot in bootRoms)
                {
                    string target = Path.Combine(biosPath, boot.Key);
                    string source = Path.Combine(biosPath, boot.Value);
                    if (File.Exists(target) || !File.Exists(source))
                        continue;

                    try { File.Copy(source, target); }
                    catch (Exception ex) { SimpleLogger.Instance.Error("[Gearboy] Failed to copy " + boot.Key + ": " + ex.Message); }
                }
            }

            // 2 players systems: the gb_link_2p subsystem links both Game Boys, the link option stays off
            coreSettings["gearboy_link_enable"] = "Disabled";
            if (system == "gb2players" || system == "gbc2players")
            {
                BindFeature(coreSettings, "gearboy_link_placement", "gearboy_link_placement", "Horizontal");
                BindFeature(coreSettings, "gearboy_link_audio", "gearboy_link_audio", "Screen 1");
                coreSettings["gearboy_link_screen"] = "Both Screens";
                coreSettings["gearboy_link_switch"] = "Disabled";
            }
        }

        private void ConfigureGearColeco(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "gearcoleco")
                return;

            bool adam = (system == "adam");
            coreSettings["gearcoleco_cartridge_hardware"] = adam ? "ADAM" : "ColecoVision";

            if (adam)
            {
                BindFeature(coreSettings, "gearcoleco_adam_disk_drive", "gearcoleco_adam_disk_drive", "Loaded media");
                BindFeature(coreSettings, "gearcoleco_adam_writable_media", "gearcoleco_adam_writable_media", "Save-directory working copy");
            }
            else
            {
                coreSettings["gearcoleco_adam_disk_drive"] = "Loaded media";
                coreSettings["gearcoleco_adam_writable_media"] = "Disabled";
            }

            coreSettings["gearcoleco_adam_computer_reset"] = "Idle";

            // System
            BindFeature(coreSettings, "gearcoleco_timing", "gearcoleco_timing", "Auto");
            BindFeature(coreSettings, "gearcoleco_mapper", "gearcoleco_mapper", "Auto");

            // Video
            BindFeature(coreSettings, "gearcoleco_video_chip", "gearcoleco_video_chip", "Auto");
            BindFeature(coreSettings, "gearcoleco_aspect_ratio", "gearcoleco_aspect_ratio", "1:1 PAR");
            BindFeature(coreSettings, "gearcoleco_overscan", "gearcoleco_overscan", "Disabled");
            BindBoolFeature(coreSettings, "gearcoleco_no_sprite_limit", "gearcoleco_no_sprite_limit", "Enabled", "Disabled");

            // Controls
            BindBoolFeature(coreSettings, "gearcoleco_up_down_allowed", "gearcoleco_up_down_allowed", "Enabled", "Disabled");
            BindFeature(coreSettings, "gearcoleco_spinners", "gearcoleco_spinners", "Disabled");
            BindFeatureSlider(coreSettings, "gearcoleco_spinner_sensitivity", "gearcoleco_spinner_sensitivity", "1");

            BindFeature(retroarchConfig, "input_libretro_device_p1", "gearcoleco_controller", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "gearcoleco_controller", "1");
        }

        private void ConfigureGearGrafx(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "geargrafx")
                return;

            BindFeature(coreSettings, "geargrafx_aspect_ratio", "geargrafx_aspect_ratio", "1:1 PAR");
            BindFeature(coreSettings, "geargrafx_overscan", "geargrafx_overscan", "Disabled");
            BindFeature(coreSettings, "geargrafx_palette", "geargrafx_palette", "Standard RGB");

            BindFeature(coreSettings, "geargrafx_console_type", "geargrafx_console_type", "Auto");
            BindFeature(coreSettings, "geargrafx_cdrom_type", "geargrafx_cdrom_type", "Auto");

            // LD-ROM2 games that need a card expect System Card 1.0
            string cdromBios = "System Card 3";
            if (system == "laseractive" && File.Exists(Path.Combine(AppConfig.GetFullPath("bios"), "syscard1.pce")))
                cdromBios = "System Card 1";

            BindFeature(coreSettings, "geargrafx_cdrom_bios", "geargrafx_cdrom_bios", cdromBios);

            BindBoolFeature(coreSettings, "geargrafx_no_sprite_limit", "geargrafx_no_sprite_limit", "Enabled", "Disabled");
            BindBoolFeature(coreSettings, "geargrafx_cdrom_fast_forward", "geargrafx_cdrom_fast_forward", "Enabled", "Disabled");

            // Netplay needs deterministic power-on values
            coreSettings["geargrafx_deterministic_netplay"] = string.IsNullOrEmpty(SystemConfig["netplaymode"]) ? "Disabled" : "Enabled";

            if (system == "laseractive")
            {
                BindFeature(coreSettings, "geargrafx_laseractive_region", "geargrafx_laseractive_region", "Auto");
                BindFeature(coreSettings, "geargrafx_laseractive_aspect_ratio", "geargrafx_laseractive_aspect_ratio", "4:3 DAR");

                // NEC PAC firmware: reuse the files set up for ares (bios\laseractive) under the names the core expects
                string biosPath = AppConfig.GetFullPath("bios");
                if (!string.IsNullOrEmpty(biosPath))
                {
                    var pacBios = new Dictionary<string, string>()
                    {
                        { "pac-n10.bin", "[BIOS] LaserActive PAC-N10 (US) (v1.02).bin" },
                        { "pac-n1.bin", "[BIOS] LaserActive PAC-N1 (Japan) (v1.02).bin" },
                        { "pce-lp1.bin", "[BIOS] LaserActive PCE-LP1 (Japan) (v1.02).bin" }
                    };

                    foreach (var bios in pacBios)
                    {
                        string target = Path.Combine(biosPath, bios.Key);
                        string source = Path.Combine(biosPath, "laseractive", bios.Value);
                        if (File.Exists(target) || !File.Exists(source))
                            continue;

                        try { File.Copy(source, target); }
                        catch (Exception ex) { SimpleLogger.Instance.Error("[Geargrafx] Failed to copy " + bios.Key + ": " + ex.Message); }
                    }
                }
            }

            if (!SystemConfig.isOptSet("geargrafx_turbotap"))
            {
                if (this.Controllers.Any(c => c.PlayerIndex == 2))
                    coreSettings["geargrafx_turbotap"] = "Enabled";
                else
                    coreSettings["geargrafx_turbotap"] = "Disabled";
            }

            else
                BindBoolFeature(coreSettings, "geargrafx_turbotap", "geargrafx_turbotap", "Enabled", "Disabled");

            BindFeature(retroarchConfig, "input_libretro_device_p1", "geargrafx_controller", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "geargrafx_controller", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p3", "geargrafx_controller", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p4", "geargrafx_controller", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p5", "geargrafx_controller", "1");
        }

        private void ConfigureGearlynx(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "gearlynx")
                return;

            BindFeature(coreSettings, "gearlynx_aspect_ratio", "gearlynx_aspect_ratio", "1:1 PAR");
            BindFeature(coreSettings, "gearlynx_rotation", "gearlynx_rotation", "Auto");

            // ComLynx: 2 to 4 linked Lynx on one screen, one controller per screen
            string players = SystemConfig["gearlynx_link_players"];
            if (players == "2" || players == "3" || players == "4")
            {
                coreSettings["gearlynx_link_enable"] = "Enabled";
                coreSettings["gearlynx_link_players"] = players;
                BindFeature(coreSettings, "gearlynx_link_placement", "gearlynx_link_placement", "Grid");
                coreSettings["gearlynx_link_screen"] = "All Screens";
                coreSettings["gearlynx_link_switch"] = "Disabled";
                SystemConfig["bezel"] = "none";
            }
            else
                coreSettings["gearlynx_link_enable"] = "Disabled";
        }

        private void ConfigureGearSystem(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "gearsystem")
                return;

            if (SystemConfig.getOptBoolean("gearsystem_system"))
            {
                switch (system)
                {
                    case "mastersystem":
                    case "sms":
                    case "ms":
                        coreSettings["gearsystem_system"] = "Master System / Mark III";
                        break;
                    case "gamegear":
                    case "gg":
                        coreSettings["gearsystem_system"] = "Game Gear (2 ASIC)";
                        break;
                    case "sg1000":
                    case "sg-1000":
                    case "multivision":
                        coreSettings["gearsystem_system"] = "SG-1000 / Multivision";
                        break;
                    default:
                        coreSettings["gearsystem_system"] = "Auto";
                        break;
                }
            }
            else
                coreSettings["gearsystem_system"] = "Auto";

            BindFeature(coreSettings, "gearsystem_region", "gearsystem_region", "Auto");
            BindFeature(coreSettings, "gearsystem_timing", "gearsystem_timing", "Auto");
            BindFeature(coreSettings, "gearsystem_aspect_ratio", "gearsystem_aspect_ratio", "1:1 PAR");
            BindFeature(coreSettings, "gearsystem_hide_left_bar", "gearsystem_hide_left_bar", "No");
            BindBoolFeature(coreSettings, "gearsystem_bios_gg", "gearsystem_bios_gg", "Enabled", "Disabled");
            BindBoolFeature(coreSettings, "gearsystem_bios_sms", "gearsystem_bios_sms", "Enabled", "Disabled");
            BindBoolFeature(coreSettings, "gearsystem_ym2413", "gearsystem_ym2413", "Disabled", "Auto");
            BindFeature(coreSettings, "gearsystem_overscan", "gearsystem_overscan", "Disabled");
            BindBoolFeature(coreSettings, "gearsystem_no_sprite_limit", "gearsystem_no_sprite_limit", "Enabled", "Disabled");
            BindFeature(coreSettings, "gearsystem_glasses", "gearsystem_glasses", "Both Eyes / OFF");

            // Game Gear link cable: two systems side by side, the wide picture does not fit a bezel
            BindBoolFeature(coreSettings, "gearsystem_link_enable", "gearsystem_link_enable", "Enabled", "Disabled");
            BindFeature(coreSettings, "gearsystem_link_placement", "gearsystem_link_placement", "Horizontal");
            if (SystemConfig.getOptBoolean("gearsystem_link_enable"))
                SystemConfig["bezel"] = "none";

            // Controls
            if (Features.IsSupported("gearsystem_controller"))
            {
                string p1Device = SystemConfig.GetValueOrDefault("gearsystem_controller", "1");
                retroarchConfig["input_libretro_device_p1"] = p1Device;
                retroarchConfig["input_libretro_device_p2"] = (p1Device == "257" || p1Device == "517") ? p1Device : "1";
            }

            // Guns
            BindBoolFeature(coreSettings, "gearsystem_lightgun_crosshair", "gearsystem_lightgun_crosshair", "Enabled", "Disabled");
            SetupLightGuns(retroarchConfig, "260", core);
        }

        private void ConfigureGearTowns(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "geartowns")
                return;

            // Emulations
            BindFeature(coreSettings, "geartowns_model", "geartowns_model", "auto");
            BindFeature(coreSettings, "geartowns_cpu_clock", "geartowns_cpu_clock", "auto");
            BindFeature(coreSettings, "geartowns_main_ram", "geartowns_main_ram", "auto");
            BindBoolFeatureOn(coreSettings, "geartowns_dynarec", "geartowns_dynarec", "Enabled", "Disabled");
            BindFeature(coreSettings, "geartowns_boot_device", "geartowns_boot_device", "auto");
            BindBoolFeature(coreSettings, "geartowns_cmos", "geartowns_cmos", "Per Game", "Shared");

            // Display
            BindFeature(coreSettings, "geartowns_aspect_ratio", "geartowns_aspect_ratio", "4:3 DAR");
            BindBoolFeatureOn(coreSettings, "geartowns_native_resolution", "geartowns_native_resolution", "Enabled", "Disabled");
            BindFeature(coreSettings, "geartowns_frameskip", "geartowns_frameskip", "Disabled");
            BindFeature(coreSettings, "geartowns_frameskip_threshold", "geartowns_frameskip_threshold", "33");

            // CD-ROM
            BindFeature(coreSettings, "geartowns_cdrom_speed", "geartowns_cdrom_speed", "1x");
            BindBoolFeature(coreSettings, "geartowns_cdrom_preload", "geartowns_cdrom_preload", "Enabled", "Disabled");

            // Floppy
            BindFeature(coreSettings, "geartowns_floppy_drive", "geartowns_floppy_drive", "Floppy 1");
            BindBoolFeature(coreSettings, "geartowns_floppy_multidrive", "geartowns_floppy_multidrive", "Enabled", "Disabled");
            BindBoolFeature(coreSettings, "geartowns_save_disk", "geartowns_save_disk", "Enabled", "Disabled");

            // Input
            BindBoolFeature(coreSettings, "geartowns_up_down_allowed", "geartowns_up_down_allowed", "Enabled", "Disabled");
            BindFeature(coreSettings, "geartowns_mouse_sensitivity", "geartowns_mouse_sensitivity", "5");
            BindFeature(coreSettings, "geartowns_analog_mouse", "geartowns_analog_mouse", "Disabled");
            BindFeature(coreSettings, "geartowns_analog_mouse_speed", "geartowns_analog_mouse_speed", "5");

            // Controls
            BindFeature(retroarchConfig, "input_libretro_device_p1", "geartowns_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "geartowns_controller2", "1");
        }

        private void ConfigureGenesisPlusGX(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "genesis_plus_gx" && core != "genesis_plus_gx_expanded")
                return;

            coreSettings["genesis_plus_gx_system_bram"] = "per game";

            if (SystemConfig.isOptSet("gen_ym2413") && !string.IsNullOrEmpty(SystemConfig["gen_ym2413"]))
                BindBoolFeature(coreSettings, "genesis_plus_gx_ym2413", "gen_ym2413", "enabled", "disabled");
            else
                coreSettings["genesis_plus_gx_ym2413"] = "auto";

            BindBoolFeatureOn(coreSettings, "genesis_plus_gx_addr_error", "gen_addr_error", "enabled", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_lock_on", "lock_on", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_ym2612", "ym2612", "mame (ym2612)");
            BindFeature(coreSettings, "genesis_plus_gx_blargg_ntsc_filter", "ntsc_filter", "disabled");
            BindBoolFeature(coreSettings, "genesis_plus_gx_lcd_filter", "gen_lcd_filter", "enabled", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_overscan", "genesis_plus_gx_overscan", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_render", "render", "single field");
            BindBoolFeatureOn(coreSettings, "genesis_plus_gx_force_dtack", "genesis_plus_gx_force_dtack", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "genesis_plus_gx_overclock", "genesis_plus_gx_overclock", "100");
            BindBoolFeature(coreSettings, "genesis_plus_gx_no_sprite_limit", "genesis_plus_gx_no_sprite_limit", "enabled", "disabled");
            BindBoolFeature(coreSettings, "genesis_plus_gx_bios", "genesis_plus_gx_bios", "enabled", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_add_on", "genesis_plus_gx_add_on", "auto");
            BindFeature(coreSettings, "genesis_plus_gx_left_border", "genesis_plus_gx_left_border", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_region_detect", "genesis_plus_gx_region", "auto");
            BindFeature(coreSettings, "genesis_plus_gx_vdp_mode", "genesis_plus_gx_vdp_mode", "auto");

            // Audio Filter
            if (Features.IsSupported("gen_audio_filter"))
            {
                if (SystemConfig.isOptSet("gen_audio_filter") && SystemConfig["gen_audio_filter"].ToIntegerString() != "0")
                {
                    coreSettings["genesis_plus_gx_audio_filter"] = "low-pass";
                    coreSettings["genesis_plus_gx_lowpass_range"] = SystemConfig["gen_audio_filter"].ToIntegerString();
                }
                else
                {
                    coreSettings["genesis_plus_gx_audio_filter"] = "disabled";
                    coreSettings["genesis_plus_gx_lowpass_range"] = "60";
                }
            }

            // Controls
            if (SystemConfig.isOptSet("genesis_plus_gx_controller") && !string.IsNullOrEmpty(SystemConfig["genesis_plus_gx_controller"]))
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["genesis_plus_gx_controller"];
                }
            }
            else
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            BindBoolFeature(coreSettings, "genesis_plus_gx_gun_cursor", "gen_gun_cursor", "enabled", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_gun_input", "gun_input", "lightgun");

            if (SystemConfig.getOptBoolean("use_guns"))
            {
                if (system == "mastersystem")
                    SetupLightGuns(retroarchConfig, "260", core);
                else
                {
                    var gunId = "516";

                    var gunInfo = Program.GunGames.FindGunGame(system, SystemConfig["rom"]);
                    if (gunInfo != null && gunInfo.GunType == "justifier")
                        gunId = "772";

                    SetupLightGuns(retroarchConfig, gunId, core, 2);
                }
            }
        }

        private void ConfigureGenesisPlusGXWide(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "genesis_plus_gx_wide")
                return;

            if (SystemConfig.isOptSet("ratio") && !SystemConfig.isOptSet("bezel"))
            {
                int idx = ratioIndexes.IndexOf(SystemConfig["ratio"]);
                if (idx == 1 || idx == 2 || idx == 4 || idx == 6 || idx == 7 || idx == 9 || idx == 14 || idx == 16 || idx == 18 || idx == 19)
                {
                    retroarchConfig["aspect_ratio_index"] = idx.ToString();
                    retroarchConfig["video_aspect_ratio_auto"] = "false";
                    SystemConfig["bezel"] = "none";
                }
            }
            else
            {
                retroarchConfig["aspect_ratio_index"] = "1";
                retroarchConfig["video_aspect_ratio_auto"] = "false";
                SystemConfig["bezel"] = "none";
            }

            coreSettings["genesis_plus_gx_wide_system_bram"] = "per game";

            if (SystemConfig.isOptSet("gen_ym2413") && !string.IsNullOrEmpty(SystemConfig["gen_ym2413"]))
                BindBoolFeature(coreSettings, "genesis_plus_gx_wide_ym2413", "gen_ym2413", "enabled", "disabled");
            else
                coreSettings["genesis_plus_gx_wide_ym2413"] = "auto";

            BindBoolFeatureOn(coreSettings, "genesis_plus_gx_wide_addr_error", "gen_addr_error", "enabled", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_wide_lock_on", "lock_on", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_wide_ym2612", "ym2612", "mame (ym2612)");
            BindFeature(coreSettings, "genesis_plus_gx_wide_blargg_ntsc_filter", "ntsc_filter", "disabled");
            BindBoolFeature(coreSettings, "genesis_plus_gx_wide_lcd_filter", "gen_lcd_filter", "enabled", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_wide_overscan", "genesis_plus_gx_overscan", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_wide_render", "render", "single field");
            BindBoolFeatureOn(coreSettings, "genesis_plus_gx_wide_force_dtack", "genesis_plus_gx_force_dtack", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "genesis_plus_gx_wide_overclock", "genesis_plus_gx_overclock", "100");
            BindBoolFeature(coreSettings, "genesis_plus_gx_wide_no_sprite_limit", "genesis_plus_gx_no_sprite_limit", "enabled", "disabled");
            BindBoolFeature(coreSettings, "genesis_plus_gx_wide_bios", "genesis_plus_gx_bios", "enabled", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_wide_add_on", "genesis_plus_gx_add_on", "auto");
            BindFeatureSlider(coreSettings, "genesis_plus_gx_wide_h40_extra_columns", "gen_h40_extra_columns", "10");
            BindFeature(coreSettings, "genesis_plus_gx_wide_left_border", "genesis_plus_gx_left_border", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_wide_region_detect", "genesis_plus_gx_region", "auto");
            BindFeature(coreSettings, "genesis_plus_gx_wide_vdp_mode", "genesis_plus_gx_vdp_mode", "auto");

            // Audio Filter
            if (Features.IsSupported("gen_audio_filter"))
            {
                if (SystemConfig.isOptSet("gen_audio_filter") && SystemConfig["gen_audio_filter"].ToIntegerString() != "0")
                {
                    coreSettings["genesis_plus_gx_wide_audio_filter"] = "low-pass";
                    coreSettings["genesis_plus_gx_wide_lowpass_range"] = SystemConfig["gen_audio_filter"].ToIntegerString();
                }
                else
                {
                    coreSettings["genesis_plus_gx_wide_audio_filter"] = "disabled";
                    coreSettings["genesis_plus_gx_wide_lowpass_range"] = "60";
                }
            }

            // Controls
            BindFeature(retroarchConfig, "input_libretro_device_p1", "genesis_plus_gx_controller", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "genesis_plus_gx_controller", "1");

            BindBoolFeature(coreSettings, "genesis_plus_gx_wide_gun_cursor", "gen_gun_cursor", "enabled", "disabled");
            BindFeature(coreSettings, "genesis_plus_gx_wide_gun_input", "gun_input", "lightgun");

            if (SystemConfig.getOptBoolean("use_guns"))
            {
                if (system == "mastersystem")
                    SetupLightGuns(retroarchConfig, "260", core);
                else
                {
                    var gunId = "516";

                    var gunInfo = Program.GunGames.FindGunGame(system, SystemConfig["rom"]);
                    if (gunInfo != null && gunInfo.GunType == "justifier")
                        gunId = "772";

                    SetupLightGuns(retroarchConfig, gunId, core, 2);
                }
            }
        }

        private void ConfigureGeolith(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "geolith")
                return;

            BindBoolFeature(coreSettings, "geolith_4player", "geolith_4player", "on", "off");
            BindFeature(coreSettings, "geolith_aspect", "geolith_aspect", "1:1");
            BindBoolFeature(coreSettings, "geolith_freeplay", "geolith_freeplay", "on", "off");
            BindBoolFeature(coreSettings, "geolith_oc", "geolith_oc", "on", "off");
            BindFeature(coreSettings, "geolith_region", "geolith_region", "us");
            BindBoolFeature(coreSettings, "geolith_settingmode", "geolith_settingmode", "on", "off");
            BindFeature(coreSettings, "geolith_system_type", "geolith_system_type", "aes");
            BindFeature(coreSettings, "geolith_sprlimit", "geolith_sprlimit", "96");

            // Neo Geo CD: needs neocd.zip and neocdz.zip (MAME BIOS)
            BindFeature(coreSettings, "geolith_cd_system_type", "geolith_cd_system_type", "cdz");
            BindBoolFeature(coreSettings, "geolith_cd_speed_hack", "geolith_cd_speed_hack", "enabled", "disabled");
            BindBoolFeature(coreSettings, "geolith_cd_skip_loading", "geolith_cd_skip_loading", "enabled", "disabled");
        }

        private void ConfigureGong(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "gong")
                return;

            BindFeature(coreSettings, "gong_player2", "gong_player2", "CPU");
        }

        private void Configuregpsp(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "gpsp")
                return;

            BindFeature(coreSettings, "gpsp_bios", "gpsp_bios", "auto");    // builtin, official
            BindBoolFeature(coreSettings, "gpsp_boot_mode", "gpsp_boot_mode", "bios", "game");
            BindBoolFeature(coreSettings, "gpsp_color_correction", "gpsp_color_correction", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "gpsp_drc", "gpsp_drc", "enabled", "disabled");
            BindBoolFeature(coreSettings, "gpsp_frame_mixing", "gpsp_frame_mixing", "enabled", "disabled");
            BindBoolFeature(coreSettings, "gpsp_sprlim", "gpsp_sprlim", "enabled", "disabled");
        }

        private void ConfigureHandy(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "handy")
                return;

            BindFeature(coreSettings, "handy_rot", "handy_rot", "Auto");
            BindFeature(coreSettings, "handy_gfx_colors", "handy_gfx_colors", "16bit");
            BindFeature(coreSettings, "handy_lcd_ghosting", "handy_lcd_ghosting", "disabled");
        }

        private void ConfigureHatari2014(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "hatari2014")
                return;

            // Old libretro Hatari core (1.8) : TOS files are read from bios\tos.img ("default") or bios\hatari\tos\
            string tos = SystemConfig["hatari2014_tos"];
            if (!string.IsNullOrEmpty(tos) && tos != "default" && File.Exists(Path.Combine(AppConfig.GetFullPath("bios"), "hatari", "tos", tos)))
                coreSettings["hatari_tosimage"] = tos;
            else
                coreSettings["hatari_tosimage"] = "default";

            BindFeature(coreSettings, "hatari_machinetype", "hatari_machinetype", "st");
            BindFeature(coreSettings, "hatari_ramsize", "hatari_ramsize", "1");

            BindBoolFeatureOn(coreSettings, "hatari_video_crop_overscan", "hatari_video_crop_overscan", "true", "false");
            BindBoolFeature(coreSettings, "hatari_fastboot", "hatari_fastboot", "true", "false");
            BindBoolFeatureOn(coreSettings, "hatari_twojoy", "hatari_twojoy", "true", "false");
            BindBoolFeatureOn(coreSettings, "hatari_led_status_display", "hatari_led_status_display", "true", "false");
        }

        private void ConfigureHatariB(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "hatarib")
                return;

            string biosPath = AppConfig.GetFullPath("bios");
            string tosImg = Path.Combine(biosPath, "tos.img");
            string hatariBPath = Path.Combine(biosPath, "hatarib");

            // Game content : floppies, hard disks and autostart (hatariB m3u format)
            bool hasFloppy, hasHardDiskImage, hasGemdos, hasAutoRun;
            GetHatariBContent(SystemConfig["rom"], out hasFloppy, out hasHardDiskImage, out hasGemdos, out hasAutoRun);

            // TOS
            string tosValue = null;
            string tos = SystemConfig["hatarib_tos"];

            if (SystemConfig.isOptSet("hatarib_tos") && !string.IsNullOrEmpty(tos))
            {
                if (tos == "tosimg")
                {
                    if (File.Exists(tosImg))
                        tosValue = "<tos.img>";
                }
                else if (tos.StartsWith("etos"))
                    tosValue = "<" + tos + ">";
                else
                {
                    // hatariB only lists TOS files from bios\hatarib : copy the file shared with Hatari standalone (bios\hatari\tos) if needed
                    string tosPath = Path.Combine(hatariBPath, tos);
                    string sharedTosPath = Path.Combine(biosPath, "hatari", "tos", tos);

                    if (!File.Exists(tosPath) && File.Exists(sharedTosPath))
                    {
                        try
                        {
                            if (!Directory.Exists(hatariBPath))
                                Directory.CreateDirectory(hatariBPath);

                            File.Copy(sharedTosPath, tosPath);
                            SimpleLogger.Instance.Info("[Generator] hatariB: " + tos + " copied to bios\\hatarib.");
                        }
                        catch { }
                    }

                    if (File.Exists(tosPath))
                        tosValue = "hatarib/" + tos;
                }

                if (tosValue == null)
                    SimpleLogger.Instance.Warning("[Generator] hatariB: TOS " + tos + " not found, using default TOS.");
            }

            if (tosValue == null)
            {
                tosValue = "<etos1024k>";

                if (File.Exists(tosImg))
                {
                    tosValue = "<tos.img>";

                    // Original TOS needs a driver inside hard disk images, autostart and GEMDOS hard disk need TOS 1.04 or later
                    bool isEmuTos;
                    int tosVersion = HatariGenerator.GetTosVersion(tosImg, out isEmuTos);
                    bool oldTos = !isEmuTos && tosVersion > 0 && tosVersion < 0x0104;

                    if ((hasHardDiskImage && !isEmuTos) || ((hasGemdos || hasAutoRun) && oldTos))
                    {
                        tosValue = "<etos1024k>";
                        SimpleLogger.Instance.Info("[Generator] hatariB: hard disk or autostart detected, using EmuTOS.");
                    }
                }
            }

            coreSettings["hatarib_tos"] = tosValue;

            BindFeature(coreSettings, "hatarib_aspect", "hatarib_aspect", "0");
            BindFeature(coreSettings, "hatarib_monitor", "hatarib_monitor", "1");
            BindFeature(coreSettings, "hatarib_samplerate", "hatarib_samplerate", "48000");
            BindFeature(coreSettings, "hatarib_lpf", "hatarib_lpf", "3");
            BindFeature(coreSettings, "hatarib_machine", "hatarib_machine", "0");
            BindFeature(coreSettings, "hatarib_memory", "hatarib_memory", "1024");
            BindFeature(coreSettings, "hatarib_cpu_clock", "hatarib_cpu_clock", "-1");
            BindBoolFeatureOn(coreSettings, "hatarib_fast_floppy", "hatarib_fast_floppy", "1", "0");
            BindBoolFeatureOn(coreSettings, "hatarib_cycle_exact", "hatarib_cycle_exact", "1", "0");
            BindBoolFeatureOn(coreSettings, "hatarib_mouse_port", "hatarib_mouse_port", "1", "0");
            BindFeature(coreSettings, "hatarib_statusbar", "hatarib_statusbar", "1");
            BindFeature(coreSettings, "hatarib_borders", "hatarib_borders", "2");
            BindFeature(coreSettings, "hatarib_emutos_framerate", "hatarib_emutos_framerate", "-1");
            BindFeature(coreSettings, "hatarib_emutos_region", "hatarib_emutos_region", "-1");

            // No 5 seconds welcome message at each launch
            coreSettings["hatarib_show_welcome"] = "0";

            // Boot from hard disk when the game has a hard disk and no floppy
            if (SystemConfig.isOptSet("hatarib_hardboot") && !string.IsNullOrEmpty(SystemConfig["hatarib_hardboot"]))
                coreSettings["hatarib_hardboot"] = SystemConfig["hatarib_hardboot"];
            else
                coreSettings["hatarib_hardboot"] = ((hasHardDiskImage || hasGemdos) && !hasFloppy) ? "1" : "0";
        }

        /// <summary>
        /// Content of a game for hatariB : single file or m3u playlist (one image per line, #AUTO: directive).
        /// Also supports the RetroBat GEMDOS convention : m3u next to a folder with the same name.
        /// </summary>
        private static void GetHatariBContent(string rom, out bool hasFloppy, out bool hasHardDiskImage, out bool hasGemdos, out bool hasAutoRun)
        {
            hasFloppy = hasHardDiskImage = hasGemdos = hasAutoRun = false;

            if (string.IsNullOrEmpty(rom))
                return;

            string[] hardDiskExtensions = new string[] { ".acsi", ".ahd", ".vhd", ".scsi", ".shd", ".ide" };
            var files = new List<string>();

            if (Path.GetExtension(rom).ToLowerInvariant() == ".m3u")
            {
                string m3uFolder = Path.Combine(Path.GetDirectoryName(rom), Path.GetFileNameWithoutExtension(rom));
                if (Directory.Exists(m3uFolder))
                    hasGemdos = true;

                try
                {
                    foreach (var line in File.ReadAllLines(rom))
                    {
                        string entry = line.Trim();
                        if (entry.StartsWith("#AUTO:", StringComparison.OrdinalIgnoreCase))
                            hasAutoRun = true;
                        else if (!string.IsNullOrEmpty(entry) && !entry.StartsWith("#"))
                            files.Add(entry);
                    }
                }
                catch { }
            }
            else
                files.Add(rom);

            foreach (var file in files)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();

                if (hardDiskExtensions.Contains(ext))
                    hasHardDiskImage = true;
                else if (ext == ".gem")
                    hasGemdos = true;
                else
                    hasFloppy = true;
            }
        }

        private void ConfigureJollyCV(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "jollycv")
                return;

            // JollyCV only reads bios\coleco.rom: reuse colecovision.rom (same file) when coleco.rom is missing
            string biosPath = AppConfig.GetFullPath("bios");
            if (!string.IsNullOrEmpty(biosPath))
            {
                string colecoRom = Path.Combine(biosPath, "coleco.rom");
                string colecoVisionRom = Path.Combine(biosPath, "colecovision.rom");
                if (!File.Exists(colecoRom) && File.Exists(colecoVisionRom))
                {
                    try { File.Copy(colecoVisionRom, colecoRom); }
                    catch (Exception ex) { SimpleLogger.Instance.Warning("[Generator] Could not copy colecovision.rom to coleco.rom: " + ex.Message); }
                }
            }

            coreSettings["jollycv_autoreset"] = "on";
            BindFeature(coreSettings, "jollycv_aspect", "jollycv_aspect", "Auto");
            BindFeature(coreSettings, "jollycv_tmspalette", "jollycv_tmspalette", "TeaTime");
            BindBoolFeature(coreSettings, "jollycv_nosprlimit", "jollycv_nosprlimit", "on", "off");
        }

        private void ConfigureKronos(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "kronos")
                return;

            BindBoolFeatureOn(coreSettings, "kronos_use_beetle_saves", "kronos_use_beetle_saves", "enabled", "disabled");

            coreSettings["kronos_multitap_port1"] = "disabled";
            coreSettings["kronos_multitap_port2"] = "disabled";
            if (SystemConfig.isOptSet("kronos_multitap") && !string.IsNullOrEmpty(SystemConfig["kronos_multitap"]))
            {
                switch (SystemConfig["kronos_multitap"])
                {
                    case "disabled":
                        coreSettings["kronos_multitap_port1"] = "disabled";
                        coreSettings["kronos_multitap_port2"] = "disabled";
                        break;
                    case "port1":
                        coreSettings["kronos_multitap_port1"] = "enabled";
                        coreSettings["kronos_multitap_port2"] = "disabled";
                        break;
                    case "port2":
                        coreSettings["kronos_multitap_port1"] = "disabled";
                        coreSettings["kronos_multitap_port2"] = "enabled";
                        break;
                    case "ports":
                        coreSettings["kronos_multitap_port1"] = "enabled";
                        coreSettings["kronos_multitap_port2"] = "enabled";
                        break;
                }
            }

            BindFeature(coreSettings, "kronos_addon_cartridge", "kronos_addon_cartridge", "512K_backup_ram");
            BindBoolFeature(coreSettings, "kronos_bandingmode", "kronos_bandingmode", "enabled", "disabled");
            BindBoolFeature(coreSettings, "kronos_force_downsampling", "kronos_force_downsampling", "enabled", "disabled");
            BindFeature(coreSettings, "kronos_language_id", "kronos_language_id", "English");
            BindBoolFeature(coreSettings, "kronos_meshmode", "saturn_meshmode", "enabled", "disabled");
            BindFeature(coreSettings, "kronos_resolution_mode", "kronos_resolution_mode", "original");
            BindFeature(coreSettings, "kronos_videoformattype", "kronos_videoformattype", "auto");
            BindFeatureSlider(coreSettings, "kronos_skipframe", "kronos_skipframe", "0");

            if (system == "segastv")
            {
                BindFeature(coreSettings, "kronos_stv_favorite_region", "kronos_stv_favorite_region", "EU");
                coreSettings["kronos_service_enabled"] = ArcadeTestService("kronos_service_enabled") ? "enabled" : "disabled";
            }

            // Controls
            if (SystemConfig.isOptSet("kronos_controller") && !string.IsNullOrEmpty(SystemConfig["kronos_controller"]))
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["kronos_controller"];
                }
            }
            else
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            SetupLightGuns(retroarchConfig, "2", core);     // Kronos does not have device 260, only mouse "2"

            // Disable multitap if guns are enabled
            if (SystemConfig.getOptBoolean("use_guns"))
            {
                coreSettings["kronos_multitap_port1"] = "disabled";
                coreSettings["kronos_multitap_port2"] = "disabled";
            }
        }

        private static string GetFirstPS2Bios(string biosFolder)
        {
            if (!Directory.Exists(biosFolder))
                return null;

            const long MIN_BIOS_SIZE = 4 * 1024 * 1024;
            const long MAX_BIOS_SIZE = 8 * 1024 * 1024;

            var candidates = new DirectoryInfo(biosFolder)
                .GetFiles()
                .Where(f => f.Length >= MIN_BIOS_SIZE && f.Length <= MAX_BIOS_SIZE)
                .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Select(f => f.Name)
                .ToList();

            if (candidates.Count == 0)
                return null;

            string legacyDefault = candidates.FirstOrDefault(n => n.Equals("ps2-0230a-20080220.bin", StringComparison.OrdinalIgnoreCase));

            return legacyDefault ?? candidates[0];
        }

        private void ConfigureLRPS2(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "pcsx2")
                return;

            // BIOS
            string biosRoot = retroarchConfig["system_directory"];
            if (string.IsNullOrEmpty(biosRoot))
                biosRoot = AppConfig.GetFullPath("bios");

            string ps2BiosFolder = Path.Combine(biosRoot, "pcsx2", "bios");

            if (SystemConfig.isOptSet("lrps2_bios") && !string.IsNullOrEmpty(SystemConfig["lrps2_bios"]))
            {
                string pcsx2Bios = SystemConfig["lrps2_bios"];

                if (!File.Exists(Path.Combine(ps2BiosFolder, pcsx2Bios)))
                    throw new ApplicationException("BIOS file " + pcsx2Bios + " does not exist in '" + ps2BiosFolder + "'.");

                coreSettings["pcsx2_bios"] = pcsx2Bios;
            }
            else
            {
                string autoBios = GetFirstPS2Bios(ps2BiosFolder);

                if (autoBios == null)
                    throw new ApplicationException("No valid PS2 BIOS file found in '" + ps2BiosFolder + "'.");

                coreSettings["pcsx2_bios"] = autoBios;
            }

            // SYSTEM
            BindBoolFeatureOn(coreSettings, "pcsx2_shared_memory_cards", "lrps2_shared_memory_cards", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "pcsx2_fastboot", "lrps2_fastboot", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_fastcdvd", "lrps2_fastcdvd", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_enable_cheats", "lrps2_enable_cheats", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_hint_language_unlock", "lrps2_hint_language_unlock", "enabled", "disabled");

            // RENDERER
            BindFeature(coreSettings, "pcsx2_renderer", "lrps2_renderer", "Auto");

            switch (SystemConfig["lrps2_renderer"])
            {
                case "paraLLEl-GS":
                case "Vulkan":
                    retroarchConfig["video_driver"] = "vulkan";
                    _coreVideoDriverForce = true;
                    break;
                case "D3D11":
                    retroarchConfig["video_driver"] = "d3d11";
                    _coreVideoDriverForce = true;
                    break;
                case "D3D12":
                    retroarchConfig["video_driver"] = "d3d12";
                    _coreVideoDriverForce = true;
                    break;
                case "OpenGL":
                    retroarchConfig["video_driver"] = "glcore";
                    _coreVideoDriverForce = true;
                    break;
            }

            // VIDEO
            BindFeatureSlider(coreSettings, "pcsx2_upscale_multiplier", "lrps2_upscale_multiplier", "1x Native (PS2)");
            BindFeature(coreSettings, "pcsx2_deinterlace_mode", "lrps2_deinterlace_mode", "Automatic");
            BindBoolFeatureOn(coreSettings, "pcsx2_nointerlacing_hint", "lrps2_nointerlacing_hint", "enabled", "disabled");
            BindFeature(coreSettings, "pcsx2_texture_filtering", "lrps2_texture_filtering", "Bilinear (PS2)");
            BindFeature(coreSettings, "pcsx2_trilinear_filtering", "lrps2_trilinear_filtering", "Automatic");
            BindFeature(coreSettings, "pcsx2_anisotropic_filtering", "lrps2_anisotropic_filtering", "disabled");
            BindFeature(coreSettings, "pcsx2_dithering", "lrps2_dithering", "Unscaled");
            BindFeature(coreSettings, "pcsx2_blending_accuracy", "lrps2_blending_accuracy", "Basic");
            BindFeature(coreSettings, "pcsx2_widescreen_hint", "lrps2_widescreen_hint", "disabled");
            BindFeature(coreSettings, "pcsx2_hw_download_mode", "lrps2_hw_download_mode", "Accurate");
            BindBoolFeatureOn(coreSettings, "pcsx2_pcrtc_antiblur", "lrps2_pcrtc_antiblur", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_pgs_disable_mipmaps", "lrps2_pgs_disable_mipmaps", "enabled", "disabled");

            // EMULATION
            BindBoolFeature(coreSettings, "pcsx2_game_enhancements_hint", "lrps2_game_enhancements_hint", "enabled", "disabled");
            BindFeature(coreSettings, "pcsx2_uncapped_framerate_hint", "lrps2_uncapped_framerate_hint", "disabled");
            BindFeature(coreSettings, "pcsx2_ee_cycle_rate", "lrps2_ee_cycle_rate", "100% (Normal Speed)");
            BindFeature(coreSettings, "pcsx2_ee_cycle_skip", "lrps2_ee_cycle_skip", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_mtvu", "lrps2_mtvu", "enabled", "disabled");

            // Parallel options
            BindFeature(coreSettings, "pcsx2_pgs_ssaa", "lrps2_pgs_ssaa", "Native");
            BindFeature(coreSettings, "pcsx2_pgs_high_res_scanout", "lrps2_pgs_high_res_scanout", "disabled");

            if (SystemConfig.isOptSet("lrps2_pgs_high_res_scanout") && SystemConfig["lrps2_pgs_high_res_scanout"] != "disabled")
            {
                string ssaa = SystemConfig.isOptSet("lrps2_pgs_ssaa") ? SystemConfig["lrps2_pgs_ssaa"] : "Native";

                if (!ssaa.Contains("can high-res"))
                    coreSettings["pcsx2_pgs_high_res_scanout"] = "disabled";
                else if (SystemConfig["lrps2_pgs_high_res_scanout"].StartsWith("enabled (4x") && !ssaa.Contains("can high-res 4x"))
                    coreSettings["pcsx2_pgs_high_res_scanout"] = "enabled";
            }

            // MANUAL HACKS
            BindBoolFeature(coreSettings, "pcsx2_enable_hw_hacks", "lrps2_enable_hw_hacks", "enabled", "disabled");
            BindFeature(coreSettings, "pcsx2_half_pixel_offset", "lrps2_half_pixel_offset", "disabled");
            BindFeature(coreSettings, "pcsx2_round_sprite", "lrps2_round_sprite", "disabled");
            BindFeature(coreSettings, "pcsx2_native_scaling", "lrps2_native_scaling", "disabled");
            BindFeature(coreSettings, "pcsx2_texture_inside_rt", "lrps2_texture_inside_rt", "disabled");
            BindFeature(coreSettings, "pcsx2_auto_flush", "lrps2_auto_flush", "disabled");
            BindFeature(coreSettings, "pcsx2_gpu_target_clut", "lrps2_gpu_target_clut", "disabled");
            BindFeature(coreSettings, "pcsx2_software_clut_render", "lrps2_software_clut_render", "disabled");
            BindFeatureSlider(coreSettings, "pcsx2_cpu_sprite_size", "lrps2_cpu_sprite_size", "0");
            BindFeature(coreSettings, "pcsx2_cpu_sprite_level", "lrps2_cpu_sprite_level", "Sprites Only");
            BindBoolFeature(coreSettings, "pcsx2_align_sprite", "lrps2_align_sprite", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_merge_sprite", "lrps2_merge_sprite", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_force_sprite_position", "lrps2_force_sprite_position", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_unscaled_palette_draw", "lrps2_unscaled_palette_draw", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_gpu_palette_conversion", "lrps2_gpu_palette_conversion", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_preload_frame_data", "lrps2_preload_frame_data", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_disable_depth_conversion", "lrps2_disable_depth_conversion", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_framebuffer_conversion", "lrps2_framebuffer_conversion", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx2_disable_partial_invalidation", "lrps2_disable_partial_invalidation", "enabled", "disabled");

            // CONTROLS
            if (Features.IsSupported("lrps2_axis_scale"))
            {
                string sensitivity = SystemConfig.isOptSet("lrps2_axis_scale") && !string.IsNullOrEmpty(SystemConfig["lrps2_axis_scale"])
                    ? SystemConfig["lrps2_axis_scale"].ToIntegerString() + "%"
                    : "133%";   // core default

                coreSettings["pcsx2_axis_scale1"] = sensitivity;
                coreSettings["pcsx2_axis_scale2"] = sensitivity;
            }

            if (Features.IsSupported("lrps2_axis_deadzone"))
            {
                string deadzone = SystemConfig.isOptSet("lrps2_axis_deadzone") && !string.IsNullOrEmpty(SystemConfig["lrps2_axis_deadzone"])
                    ? SystemConfig["lrps2_axis_deadzone"].ToIntegerString() + "%"
                    : "15%";    // core default

                coreSettings["pcsx2_axis_deadzone1"] = deadzone;
                coreSettings["pcsx2_axis_deadzone2"] = deadzone;
            }

            if (Features.IsSupported("lrps2_analog_mode"))
            {
                string analog = SystemConfig.getOptBoolean("lrps2_analog_mode") ? "enabled" : "disabled";
                coreSettings["pcsx2_analog_mode1"] = analog;
                coreSettings["pcsx2_analog_mode2"] = analog;
            }

            if (Features.IsSupported("lrps2_rumble"))
            {
                string rumble = (SystemConfig.isOptSet("lrps2_rumble") && !SystemConfig.getOptBoolean("lrps2_rumble")) ? "disabled" : "100%";
                coreSettings["pcsx2_enable_rumble1"] = rumble;
                coreSettings["pcsx2_enable_rumble2"] = rumble;
            }
        }

        private void ConfigureM2000(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "m2000")
                return;

            BindFeature(coreSettings, "m2000_keyboard_mapping", "m2000_keyboard_mapping", "symbolic");
        }

        private void ConfigureMame(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mame")
                return;

            string softLists = "enabled";

            MessSystem messSystem = MessSystem.GetMessSystem(system, SystemConfig["subcore"]);

            // Crash recovery : a previous session may have been killed before Cleanup() restored the cfg files
            string mameCfgPath = Path.Combine(AppConfig.GetFullPath("saves"), "mame", "cfg");
            FileTools.EnsureDirectoryExists(mameCfgPath);
            RestoreOrphanedMameCfg(Path.Combine(mameCfgPath, "default.cfg"));

            string orphanName = GetMameCfgName(messSystem, Path.GetFileNameWithoutExtension(SystemConfig["rom"]));
            RestoreOrphanedMameCfg(Path.Combine(mameCfgPath, orphanName + ".cfg"));

            if (messSystem != null)
            {
                CleanupMameMessConfigFiles(messSystem);

                // If we have a know system name, disable softlists as we run with CLI
                if (!string.IsNullOrEmpty(messSystem.MachineName))
                    softLists = "disabled";
            }

            coreSettings["mame_softlists_enable"] = softLists;
            coreSettings["mame_softlists_auto_media"] = softLists;
            coreSettings["mame_write_config"] = "disabled";
            coreSettings["mame_mame_paths_enable"] = "disabled";
            coreSettings["mame_saves"] = "game";

            if (SystemConfig.isOptSet("lightgun_mode") && SystemConfig["lightgun_mode"] != "none")
                coreSettings["mame_mouse_enable"] = "disabled";
            else
                BindBoolFeatureOn(coreSettings, "mame_mouse_enable", "mame_mouse_enable", "enabled", "disabled");

            BindBoolFeature(coreSettings, "mame_auto_save", "autosave", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame_buttons_profiles", "mame_buttons_profiles", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame_read_config", "mame_read_config", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame_alternate_renderer", "alternate_renderer", "enabled", "disabled");
            BindFeature(coreSettings, "mame_altres", "internal_resolution", "640x480");
            BindBoolFeature(coreSettings, "mame_cheats_enable", "cheats_enable", "enabled", "disabled");
            BindFeature(coreSettings, "mame_mame_4way_enable", "mame_mame_4way_enable", "disabled");
            BindFeature(coreSettings, "mame_lightgun_mode", "lightgun_mode", "lightgun");
            BindFeature(coreSettings, "mame_rotation_mode", "mame_rotation_mode", "internal");
            BindBoolFeatureOn(coreSettings, "mame_thread_mode", "mame_thread_mode", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame_throttle", "mame_throttle", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame_boot_to_bios", "boot_to_bios", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame_boot_to_osd", "boot_to_osd", "enabled", "disabled");

            SetupLightGuns(retroarchConfig, "1", core);

            // System specifics
            if (system == "fmtowns")
            {
                if (!SystemConfig.isOptSet("alternate_renderer"))
                    coreSettings["mame_alternate_renderer"] = "enabled";
            }

            ConfigureMameini(Path.Combine(AppConfig.GetFullPath("bios"), "mame", "ini"));
            
            string rom = SystemConfig["rom"];
            string romName = Path.GetFileNameWithoutExtension(rom);

            if (messSystem == null || (messSystem != null && messSystem.Name == "mame"))
                UpdateOrCreateMameConfigFiles(Path.Combine(AppConfig.GetFullPath("saves"), "mame", "cfg", romName + ".cfg"), romName);
        }

        private void RestoreOrphanedMameCfg(string cfgFile)
        {
            string orphan = cfgFile + ".backup";
            if (!File.Exists(orphan))
                return;

            SimpleLogger.Instance.Warning("[WARNING] Orphaned MAME cfg backup found, restoring : " + orphan);

            try
            {
                File.Copy(orphan, cfgFile, true);
                File.Delete(orphan);
            }
            catch { SimpleLogger.Instance.Warning("[WARNING] Failed to restore orphaned cfg backup."); }
        }

        private void UpdateOrCreateMameConfigFiles(string cfgFile, string romName)
        {
            // Do not create an empty cfg file just to exist : it pollutes saves\mame\cfg
            if (!File.Exists(cfgFile) && !SystemConfig.getOptBoolean("mame_remove_crosshair"))
                return;
            
            if (!File.Exists(cfgFile))
            {
                try
                {
                    var doc = new XDocument(
                        new XDeclaration("1.0", "utf-8", null),
                        new XComment(" This file is autogenerated; comments and unknown tags will be stripped "),
                        new XElement("mameconfig",
                            new XAttribute("version", "10"),
                            new XElement("system",
                                new XAttribute("name", romName)
                            )
                        )
                    );

                    var system = doc.Root?.Element("system");

                    if (SystemConfig.getOptBoolean("mame_remove_crosshair") && system != null)
                    {
                        system.Add(
                            new XElement("crosshairs",
                                new XElement("crosshair",
                                    new XAttribute("player", "0"),
                                    new XAttribute("mode", "0")
                                ), new XElement("crosshair",
                                    new XAttribute("player", "1"),
                                    new XAttribute("mode", "0")
                                    )
                            )
                        );
                    }

                    doc.Save(cfgFile);
                }
                catch { }
            }
            else
            {
                try
                {
                    var doc = XDocument.Load(cfgFile);
                    var system = doc.Root?.Element("system");

                    if (SystemConfig.getOptBoolean("mame_remove_crosshair") && system != null)
                    {
                        system?.Element("crosshairs")?.Remove();
                        system.Add(
                            new XElement("crosshairs",
                                new XElement("crosshair",
                                    new XAttribute("player", "0"),
                                    new XAttribute("mode", "0")
                                ), new XElement("crosshair",
                                    new XAttribute("player", "1"),
                                    new XAttribute("mode", "0")
                                    )
                            )
                        );
                    }
                    else
                        system?.Element("crosshairs")?.Remove();

                    doc.Save(cfgFile);
                }
                catch { }
            }
        }

        private void CleanupMameMessConfigFiles(MessSystem messSystem)
        {
            string cfgName = GetMameCfgName(messSystem, Path.GetFileNameWithoutExtension(SystemConfig["rom"]));

            try
            {
                // Remove image_directories node in cfg file
                string cfgPath = Path.Combine(AppConfig.GetFullPath("saves"), "mame", "cfg", cfgName + ".cfg");
                if (File.Exists(cfgPath))
                {
                    XDocument xml = XDocument.Load(cfgPath);

                    var image_directories = xml.Descendants().FirstOrDefault(d => d.Name == "image_directories");
                    if (image_directories != null)
                    {
                        image_directories.Remove();
                        xml.Save(cfgPath);
                    }
                }
            }
            catch { }

            try
            {
                // Remove medias declared in ini file
                string iniPath = Path.Combine(AppConfig.GetFullPath("bios"), "mame", "ini", messSystem.MachineName + ".ini");
                if (File.Exists(iniPath))
                {
                    var lines = File.ReadAllLines(iniPath);
                    var newLines = lines.Where(l =>
                        !l.StartsWith("cartridge") && !l.StartsWith("floppydisk") &&
                        !l.StartsWith("cassette") && !l.StartsWith("cdrom") &&
                        !l.StartsWith("romimage") && !l.StartsWith("memcard") &&
                        !l.StartsWith("quickload") && !l.StartsWith("harddisk") &&
                        !l.StartsWith("printout")
                        ).ToArray();                    // !l.StartsWith("autoboot_command") && !l.StartsWith("autoboot_delay") && !l.StartsWith("autoboot_script") &&

                    if (lines.Length != newLines.Length)
                        File.WriteAllLines(iniPath, newLines);
                }
            }
            catch { }
        }

        private void ConfigureMameini(string path)
        {
            if (!Directory.Exists(path))
                try { Directory.CreateDirectory(path); }
                catch { return; }

            var ini = MameIniFile.FromFile(Path.Combine(path, "mame.ini"));

            if (ini["writeconfig"] != "0")
            {
                ini["writeconfig"] = "0";
            }

            if (SystemConfig.isOptSet("mame_output") && !string.IsNullOrEmpty(SystemConfig["mame_output"]))
                ini["output"] = SystemConfig["mame_output"];
            else
                ini["output"] = "auto";

            ini.Save();

            // Plugin.ini
            var pluginsIni = MameIniFile.FromFile(Path.Combine(path, "plugin.ini"));

            if (SystemConfig.isOptSet("cheats_enable") && SystemConfig.getOptBoolean("cheats_enable"))
                pluginsIni["cheat"] = "1";
            else
                pluginsIni["cheat"] = "0";

            if (SystemConfig.isOptSet("mame_hiscore") && SystemConfig.getOptBoolean("mame_hiscore"))
                pluginsIni["hiscore"] = "1";
            else
                pluginsIni["hiscore"] = "0";

            if (SystemConfig.isOptSet("layout_enable") && !SystemConfig.getOptBoolean("layout_enable"))
                pluginsIni["layout"] = "0";
            else
                pluginsIni["layout"] = "1";

            if (SystemConfig.isOptSet("mame_offscreenreload") && SystemConfig.getOptBoolean("mame_offscreenreload"))
                pluginsIni["offscreenreload"] = "1";
            else
                pluginsIni["offscreenreload"] = "0";

            pluginsIni.Save();
        }

        private void ConfigureMame2000(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mame2000")
                return;

            coreSettings["mame2000-skip_disclaimer"] = "enabled";
            coreSettings["mame2000-show_gameinfo"] = "disabled";
        }

        private void ConfigureMame2003(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mame2003")
                return;

            coreSettings["mame2003_skip_disclaimer"] = "enabled";
            coreSettings["mame2003_skip_warnings"] = "enabled";

            BindBoolFeature(coreSettings, "mame2003_tate_mode", "mame2003_tate_mode", "enabled", "disabled");
            BindFeature(coreSettings, "mame2003_input_interface", "mame2003_input_interface", "retropad");

            BindFeature(coreSettings, "mame2003_frameskip", "mame2003_frameskip", "disabled");
            BindBoolFeatureOn(coreSettings, "mame2003_mame_remapping", "mame2003_mame_remapping", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2003_display_setup", "mame2003_display_setup", "enabled", "disabled");
            BindFeature(coreSettings, "mame2003_sample_rate", "mame2003_sample_rate", "44100");
            
            BindFeature(coreSettings, "mame2003_mouse_device", "mame2003_mouse_device", "mouse");
        }

        private void ConfigureMame2003Plus(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mame078plus" && core != "mame2003_plus")
                return;

            coreSettings["mame2003-plus_skip_disclaimer"] = "enabled";
            coreSettings["mame2003-plus_skip_warnings"] = "enabled";

            BindBoolFeature(coreSettings, "mame2003-plus_tate_mode", "mame2003-plus_tate_mode", "enabled", "disabled");
            BindFeature(coreSettings, "mame2003-plus_input_interface", "mame2003-plus_input_interface", "retropad");
            BindFeature(coreSettings, "mame2003-plus_frameskip", "mame2003-plus_frameskip", "disabled");
            BindFeature(coreSettings, "mame2003-plus_neogeo_bios", "mame2003-plus_neogeo_bios", "unibios33");

            BindBoolFeatureOn(coreSettings, "mame2003-plus_mame_remapping", "mame2003-plus_mame_remapping", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2003-plus_display_setup", "mame2003-plus_display_setup", "enabled", "disabled");
            BindFeature(coreSettings, "mame2003-plus_sample_rate", "mame2003-plus_sample_rate", "44100");

            // Controller type
            BindFeature(retroarchConfig, "input_libretro_device_p1", "mame_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "mame_controller2", "1");

            // Lightguns
            BindFeature(coreSettings, "mame2003-plus_xy_device", "mame2003-plus_xy_device", "mouse");

            SetupLightGuns(retroarchConfig, "1", core);
        }

        private void ConfigureMame2010(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mame2010")
                return;

            coreSettings["mame_current_skip_gameinfo"] = "enabled";
            coreSettings["mame_current_skip_nagscreen"] = "enabled";
            coreSettings["mame_current_skip_warnings"] = "enabled";

            BindFeature(coreSettings, "mame_current_xy_type", "mame_current_xy_type", HasMultipleGuns() ? "mouse" : "lightgun");
            BindFeature(coreSettings, "mame_current_frame_skip", "mame_current_frame_skip", "0");
            BindFeature(coreSettings, "mame_current_sample_rate", "mame_current_sample_rate", "44100Hz");
        }

        private void ConfigureMame2014(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mame2014")
                return;

            coreSettings["mame2014_boot_from_cli"] = "disabled";
            coreSettings["mame2014_hide_infoscreen"] = "enabled";
            coreSettings["mame2014_hide_nagscreen"] = "enabled";
            coreSettings["mame2014_hide_warnings"] = "enabled";

            BindBoolFeature(coreSettings, "mame2014_auto_save", "autosave", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2014_alternate_renderer", "mame2014_alternate_renderer", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2014_boot_to_osd", "mame2014_boot_to_osd", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2014_cheats_enable", "mame2014_cheats_enable", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "mame2014_mouse_enable", "mame2014_mouse_enable", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2014_throttle", "mame2014_throttle", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2014_read_config", "mame2014_read_config", "enabled", "disabled");
        }

        private void ConfigureMame2016(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mame2016")
                return;

            coreSettings["mame2016_boot_from_cli"] = "disabled";

            BindBoolFeature(coreSettings, "mame2016_auto_save", "autosave", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2016_alternate_renderer", "mame2016_alternate_renderer", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2016_throttle", "mame2016_throttle", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2016_boot_to_bios", "mame2016_boot_to_bios", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2016_boot_to_osd", "mame2016_boot_to_osd", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2016_cheats_enable", "mame2016_cheats_enable", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2016_read_config", "mame2016_read_config", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mame2016_mouse_enable", "mame2016_mouse_enable", "disabled", "enabled");

            SetupLightGuns(retroarchConfig, "1", core);
        }

        private void ConfigureMednafenLynx(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_lynx")
                return;

            BindFeature(coreSettings, "lynx_rot_screen", "lynx_rot_screen", "auto");
            BindBoolFeature(coreSettings, "lynx_force_60hz", "lynx_force_60hz", "enabled", "disabled");
        }

        private void ConfigureMednafenNgp(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_ngp")
                return;

            BindFeature(coreSettings, "ngp_language", "mednafen_ngp_language", "english");
        }

        private void ConfigureMednafenPce(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_pce")
                return;

            coreSettings["pce_show_advanced_input_settings"] = "enabled";

            BindBoolFeature(coreSettings, "pce_nospritelimit", "pce_nospritelimit", "enabled", "disabled");
            BindFeature(coreSettings, "pce_psgrevision", "pce_psgrevision", "auto");
            BindFeatureSlider(coreSettings, "pce_resamp_quality", "pce_resamp_quality", "3");
            BindFeature(coreSettings, "pce_ocmultiplier", "pce_ocmultiplier", "1");
            BindBoolFeature(coreSettings, "pce_cdimagecache", "pce_cdimagecache", "enabled", "disabled");
            BindFeature(coreSettings, "pce_cdbios", "pce_cdbios", "System Card 3");
            BindFeature(coreSettings, "pce_cdspeed", "pce_cdspeed", "1");
            BindFeature(coreSettings, "pce_palette", "pce_palette", "Composite");
            BindFeature(coreSettings, "pce_scaling", "pce_scaling", "auto");

            if (SystemConfig.isOptSet("pce_hires_blend") && !string.IsNullOrEmpty(SystemConfig["pce_hires_blend"]))
            {
                string pce_blend = SystemConfig["pce_hires_blend"].ToIntegerString();

                if (pce_blend == "0")
                    coreSettings["pce_hires_blend"] = "disabled";
                else
                    coreSettings["pce_hires_blend"] = pce_blend;
            }
            else
                coreSettings["pce_hires_blend"] = "disabled";

            BindFeature(coreSettings, "pce_h_overscan", "pce_h_overscan", "auto");
            BindFeature(coreSettings, "pce_adpcmextraprec", "pce_adpcmextraprec", "12-bit");
            BindFeatureSlider(coreSettings, "pce_adpcmvolume", "pceadpcvolume", "100");
            BindFeatureSlider(coreSettings, "pce_cddavolume", "pcecddavolume", "100");
            BindFeatureSlider(coreSettings, "pce_cdpsgvolume", "pcecdpsvolume", "100");

            // Controls : multitap needed from player 2, but breaks a few games (Cho Aniki)
            if (SystemConfig.isOptSet("pce_multitap"))
                BindBoolFeature(coreSettings, "pce_multitap", "pce_multitap", "enabled", "disabled");
            else
                coreSettings["pce_multitap"] = this.Controllers.Any(c => c.PlayerIndex == 2) ? "enabled" : "disabled";

            BindFeature(retroarchConfig, "input_libretro_device_p1", "pce_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "pce_controller2", "1");
            if (SystemConfig["pce_controller2"] == "2")
                retroarchConfig["input_player2_mouse_index"] = "0";

            if (SystemConfig.isOptSet("pce_6button") && SystemConfig.getOptBoolean("pce_6button"))
            {
                for (int i = 1; i < 6; i++)
                {
                    coreSettings["pce_default_joypad_type_p" + i] = "6 Buttons";
                }
            }
            else
            {
                for (int i = 1; i < 6; i++)
                {
                    coreSettings["pce_default_joypad_type_p" + i] = "2 Buttons";
                }
            }
        }

        private void ConfigureMednafenPceFast(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_pce_fast")
                return;

            BindFeature(coreSettings, "pce_fast_cdbios", "pce_cdbios", "System Card 3");
            BindBoolFeature(coreSettings, "pce_fast_nospritelimit", "pce_fast_nospritelimit", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "pce_fast_adpcmvolume", "pceadpcvolume", "100");
            BindFeatureSlider(coreSettings, "pce_fast_cddavolume", "pcecddavolume", "100");
            BindFeatureSlider(coreSettings, "pce_fast_cdpsgvolume", "pcecdpsvolume", "100");

            // Controls
            BindFeature(retroarchConfig, "input_libretro_device_p1", "pce_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "pce_controller2", "1");
            if (SystemConfig["pce_controller2"] == "2")
                retroarchConfig["input_player2_mouse_index"] = "0";

            if (SystemConfig.isOptSet("pce_6button") && SystemConfig.getOptBoolean("pce_6button"))
            {
                for (int i = 1; i < 6; i++)
                {
                    coreSettings["pce_fast_default_joypad_type_p" + i] = "6 Buttons";
                }
            }
            else
            {
                for (int i = 1; i < 6; i++)
                {
                    coreSettings["pce_fast_default_joypad_type_p" + i] = "2 Buttons";
                }
            }
        }

        private void ConfigureMednafenPCFX(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_pcfx")
                return;

            BindBoolFeature(coreSettings, "pcfx_nospritelimit", "pcfx_nospritelimit", "enabled", "disabled");

            BindFeature(retroarchConfig, "input_libretro_device_p1", "pcfx_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "pcfx_controller2", "1");
            if (SystemConfig["pcfx_controller2"] == "2")
                retroarchConfig["input_player2_mouse_index"] = "0";
        }

        private void ConfigureMednafenPsxHW(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_psx_hw")
                return;

            // Multitap in case of multiplayer
            if (Controllers.Count > 5)
            {
                coreSettings["beetle_psx_hw_enable_multitap_port1"] = "enabled";
                coreSettings["beetle_psx_hw_enable_multitap_port2"] = "enabled";
            }
            else if (Controllers.Count > 2)
            {
                coreSettings["beetle_psx_hw_enable_multitap_port1"] = "enabled";
                coreSettings["beetle_psx_hw_enable_multitap_port2"] = "disabled";
            }
            else
            {
                coreSettings["beetle_psx_hw_enable_multitap_port1"] = "disabled";
                coreSettings["beetle_psx_hw_enable_multitap_port2"] = "disabled";
            }

            // widescreen
            BindBoolFeature(coreSettings, "beetle_psx_hw_widescreen_hack", "widescreen_hack", "enabled", "disabled");

            if (SystemConfig.getOptBoolean("beetle_psx_hw_widescreen_hack"))
            {
                int idx = ratioIndexes.IndexOf(SystemConfig["ratio"]);
                if (idx > 0)
                {
                    retroarchConfig["aspect_ratio_index"] = idx.ToString();
                    retroarchConfig["video_aspect_ratio_auto"] = "false";
                    SystemConfig["bezel"] = "none";
                }
                else
                {
                    retroarchConfig["aspect_ratio_index"] = "1";
                    retroarchConfig["video_aspect_ratio_auto"] = "false";
                    SystemConfig["bezel"] = "none";
                    coreSettings["beetle_psx_hw_widescreen_hack_aspect_ratio"] = "16:9";
                }
            }
            // MEMCARDS
            BindBoolFeature(coreSettings, "beetle_psx_hw_enable_memcard1", "beetle_psx_hw_enable_memcard1", "enabled", "disabled");
            BindBoolFeature(coreSettings, "beetle_psx_hw_shared_memory_cards", "beetle_psx_hw_shared_memory_cards", "enabled", "disabled");

            // PGXP
            if (SystemConfig.isOptSet("mednafen_pgxp") && !string.IsNullOrEmpty(SystemConfig["mednafen_pgxp"]))
            {
                coreSettings["beetle_psx_hw_pgxp_mode"] = SystemConfig["mednafen_pgxp"];
                coreSettings["beetle_psx_hw_pgxp_texture"] = "enabled";
            }
            else
            {
                coreSettings["beetle_psx_hw_pgxp_mode"] = "disabled";
                coreSettings["beetle_psx_hw_pgxp_texture"] = "disabled";
            }

            //Custom textures
            if (SystemConfig.isOptSet("mednafen_texture_replacement") && SystemConfig.getOptBoolean("mednafen_texture_replacement"))
            {
                coreSettings["beetle_psx_hw_replace_textures"] = "enabled";
                coreSettings["beetle_psx_hw_track_textures"] = "enabled";
            }
            else
            {
                coreSettings["beetle_psx_hw_replace_textures"] = "disabled";
                coreSettings["beetle_psx_hw_track_textures"] = "disabled";
            }

            BindFeature(coreSettings, "beetle_psx_hw_internal_resolution", "beetle_psx_hw_internal_resolution", "1x(native)");
            BindFeature(coreSettings, "beetle_psx_hw_filter", "texture_filtering", "nearest");
            BindFeature(coreSettings, "beetle_psx_hw_dither_mode", "dither_mode", "disabled");
            BindFeature(coreSettings, "beetle_psx_hw_msaa", "msaa", "1x");
            BindFeature(coreSettings, "beetle_psx_hw_analog_toggle", "analog_toggle", "enabled");
            BindFeature(coreSettings, "beetle_psx_hw_widescreen_hack_aspect_ratio", "widescreen_hack_aspect_ratio", "16:9");
            BindBoolFeature(coreSettings, "beetle_psx_hw_pal_video_timing_override", "pal_video_timing_override", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "beetle_psx_hw_skip_bios", "skip_bios", "enabled", "disabled");
            BindFeature(coreSettings, "beetle_psx_hw_renderer", "mednafen_psx_renderer", "hardware");
            BindFeature(coreSettings, "beetle_psx_hw_gte_overclock", "beetle_psx_hw_gte_overclock", "disabled");
            BindFeature(coreSettings, "beetle_psx_hw_cpu_freq_scale", "beetle_psx_hw_cpu_freq_scale", "100%");
            BindFeature(coreSettings, "beetle_psx_hw_cd_access_method", "beetle_psx_hw_cd_access_method", "async");

            // BIOS
            if (!SystemConfig.getOptBoolean("beetle_psx_original_bios"))
            {
                string biosFile = Path.Combine(AppConfig.GetFullPath("bios"), "psxonpsp660.bin");
                if (File.Exists(biosFile))
                    coreSettings["beetle_psx_hw_override_bios"] = "psxonpsp";
                else if (File.Exists(Path.Combine(AppConfig.GetFullPath("bios"), "ps1_rom.bin")))
                    coreSettings["beetle_psx_hw_override_bios"] = "ps1_rom";
                else
                    coreSettings["beetle_psx_hw_override_bios"] = "disabled";
            }
            else
                coreSettings["beetle_psx_hw_override_bios"] = "disabled";

            // Controls
            for (int i = 1; i < 5; i++)
            {
                string cPlayerType = "mednafen_controller_p" + i.ToString();
                if (SystemConfig.isOptSet(cPlayerType) && !string.IsNullOrEmpty(SystemConfig[cPlayerType]))
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig[cPlayerType];
                else
                    retroarchConfig["input_libretro_device_p" + i] = "1";
            }
            if (SystemConfig["mednafen_controller_p2"] == "258")
                retroarchConfig["input_player2_mouse_index"] = "0";

            if (SystemConfig.isOptSet("mednafen_controller_p4") && !string.IsNullOrEmpty(SystemConfig["mednafen_controller_p4"]))
            {
                for (int i = 5; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["mednafen_controller_p4"];
                }
            }
            else
            {
                for (int i = 5; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            BindFeature(coreSettings, "beetle_psx_hw_gun_input_mode", "gun_input_mode", "lightgun");
            BindFeature(coreSettings, "beetle_psx_hw_gun_cursor", "gun_cursor", "cross");
            BindFeature(coreSettings, "beetle_psx_hw_analog_toggle_combo", "beetle_psx_hw_analog_toggle_combo", "l1+r1+start");

            // If lightgun is enabled, multitaps are disabled
            if (SystemConfig.getOptBoolean("use_guns"))
            {
                coreSettings["beetle_psx_hw_renderer"] = "software";                // Lightgun only works with software renderer
                coreSettings["beetle_psx_hw_enable_multitap_port1"] = "disabled";
                coreSettings["beetle_psx_hw_enable_multitap_port2"] = "disabled";
            }


            // Some games require a controller in port 1 and lightgun in port 2
            if (SystemConfig.isOptSet("psx_gunport2") && SystemConfig.getOptBoolean("psx_gunport2"))
                SetupLightGuns(retroarchConfig, "260", core, 2);
            else
                SetupLightGuns(retroarchConfig, "260", core, 1);
        }

        private void ConfigureMednafenPsx(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_psx")
                return;
        }

        private void ConfigureMednafenSaturn(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_saturn")
                return;

            bool stv = system == "segastv";

            if (stv)
                MednafenGenerator.ExtractStvBios();

            coreSettings["beetle_saturn_autortc"] = "enabled";

            // Core-managed .bkr saves: needed for previous saves, shared internal memory and Kronos "share save with mednafen"
            coreSettings["beetle_saturn_save_method"] = "mednafen";

            BindBoolFeatureOn(coreSettings, "beetle_saturn_shared_ext", "beetle_saturn_shared_ext", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "beetle_saturn_shared_int", "beetle_saturn_shared_int", "enabled", "disabled");

            BindFeature(coreSettings, "beetle_saturn_autortc_lang", "beetle_saturn_autortc_lang", "english");

            // 4MB backup cartridge = backup memory cartridge + size option
            if (SystemConfig["beetle_saturn_cart"] == "Backup Memory 4MB")
            {
                coreSettings["beetle_saturn_cart"] = "Backup Memory";
                coreSettings["beetle_saturn_backup_memory_size"] = "4MB";
            }
            else
            {
                BindFeature(coreSettings, "beetle_saturn_cart", "beetle_saturn_cart", "Auto Detect");
                coreSettings["beetle_saturn_backup_memory_size"] = "Default";
            }

            BindBoolFeature(coreSettings, "beetle_saturn_cdimagecache", "beetle_saturn_cdimagecache", "enabled", "disabled");
            BindBoolFeature(coreSettings, "beetle_saturn_mpeg_card", "beetle_saturn_mpeg_card", "enabled", "disabled");
            BindBoolFeature(coreSettings, "beetle_saturn_midsync", "beetle_saturn_midsync", "enabled", "disabled");
            BindFeature(coreSettings, "beetle_saturn_region", "beetle_saturn_region", "Auto Detect");

            // Video
            BindFeature(coreSettings, "beetle_saturn_deinterlacer", "beetle_saturn_deinterlacer", "weave");
            BindBoolFeature(coreSettings, "beetle_saturn_horizontal_blend", "beetle_saturn_horizontal_blend", "enabled", "disabled");
            BindBoolFeature(coreSettings, "beetle_saturn_mesh_transparency", "saturn_meshmode", "enabled", "disabled");

            // Controls
            BindFeature(coreSettings, "beetle_saturn_virtuagun_crosshair", "beetle_saturn_virtuagun_crosshair", "Cross", true);

            if (SystemConfig.isOptSet("beetle_saturn_mouse_sensitivity") && !string.IsNullOrEmpty(SystemConfig["beetle_saturn_mouse_sensitivity"]))
            {
                string mouse_sensitivity = SystemConfig["beetle_saturn_mouse_sensitivity"].ToIntegerString();
                coreSettings["beetle_saturn_mouse_sensitivity"] = mouse_sensitivity + "%";
            }
            else
                coreSettings["beetle_saturn_mouse_sensitivity"] = "100%";

            // ST-V only reads the standard control pad
            string deviceType = "1";
            if (!stv && SystemConfig.isOptSet("mednafen_saturn_controller") && !string.IsNullOrEmpty(SystemConfig["mednafen_saturn_controller"]))
                deviceType = SystemConfig["mednafen_saturn_controller"];

            for (int i = 1; i < 9; i++)
                retroarchConfig["input_libretro_device_p" + i] = deviceType;

            coreSettings["beetle_saturn_virtuagun_input"] = "Lightgun";
            SetupLightGuns(retroarchConfig, "260", core);

            // No multitap with guns or on ST-V (2 player ports)
            if (stv || SystemConfig.getOptBoolean("use_guns"))
            {
                coreSettings["beetle_saturn_multitap_port1"] = "disabled";
                coreSettings["beetle_saturn_multitap_port2"] = "disabled";
            }
            else
            {
                BindBoolFeature(coreSettings, "beetle_saturn_multitap_port1", "beetle_saturn_multitap_port1", "enabled", "disabled");
                BindBoolFeature(coreSettings, "beetle_saturn_multitap_port2", "beetle_saturn_multitap_port2", "enabled", "disabled");
            }
        }

        private void ConfigureMednafenSuperGrafx(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_supergrafx")
                return;

            BindFeature(retroarchConfig, "input_libretro_device_p1", "supergrafx_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "supergrafx_controller2", "1");
            if (SystemConfig["supergrafx_controller2"] == "2")
                retroarchConfig["input_player2_mouse_index"] = "0";

            if (SystemConfig.isOptSet("sgx_6button") && SystemConfig.getOptBoolean("sgx_6button"))
            {
                for (int i = 1; i < 6; i++)
                {
                    coreSettings["sgx_default_joypad_type_p" + i] = "6 Buttons";
                }
            }
            else
            {
                for (int i = 1; i < 6; i++)
                {
                    coreSettings["sgx_default_joypad_type_p" + i] = "2 Buttons";
                }
            }
        }

        private void ConfigureMednafenVB(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_vb")
                return;

            BindFeature(coreSettings, "vb_cpu_emulation", "vb_cpu_emulation", "fast");

            // 3D: anaglyph mode without preset shows the left eye only (2D)
            string mode = SystemConfig["vb_3dmode"];
            coreSettings["vb_3dmode"] = mode == "sidebyside" ? "side-by-side" : "anaglyph";

            // Both eyes side by side do not fit a bezel
            if (mode == "sidebyside")
                SystemConfig["bezel"] = "none";

            if (mode == "redblue")
                coreSettings["vb_anaglyph_preset"] = "red & blue";
            else if (mode == "redcyan")
                coreSettings["vb_anaglyph_preset"] = "red & cyan";
            else
                coreSettings["vb_anaglyph_preset"] = "disabled";

            // Palette: color of the lit pixels, on black
            string color = SystemConfig.isOptSet("vb_color_mode") && !string.IsNullOrEmpty(SystemConfig["vb_color_mode"]) ? SystemConfig["vb_color_mode"] : "red";
            coreSettings["vb_color_mode"] = "black & " + color;

            BindBoolFeatureOn(coreSettings, "vb_right_analog_to_digital", "vb_right_analog_to_digital", "enabled", "disabled");
            BindBoolFeature(coreSettings, "vb_opposite_directions", "vb_opposite_directions", "enabled", "disabled");
        }

        private void ConfigureMednafenWswan(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mednafen_wswan")
                return;

            BindFeature(coreSettings, "wswan_language", "mednafen_wswan_language", "english");
            BindFeature(coreSettings, "wswan_mono_palette", "mednafen_wswan_palette", "default");
            BindFeature(coreSettings, "wswan_rotate_display", "mednafen_wswan_rotate", "manual");

            if (!SystemConfig.isOptSet("mednafen_wswan_rotatekeymap"))
            {
                if (SystemConfig["mednafen_wswan_rotate"] == "landscape")
                    coreSettings["wswan_rotate_keymap"] = "disabled";
                else if (SystemConfig["mednafen_wswan_rotate"] == "portrait")
                    coreSettings["wswan_rotate_keymap"] = "enabled";
                else
                    coreSettings["wswan_rotate_keymap"] = "auto";
            }
            else if (!string.IsNullOrEmpty(SystemConfig["mednafen_wswan_rotatekeymap"]))
            {
                coreSettings["wswan_rotate_keymap"] = SystemConfig["mednafen_wswan_rotatekeymap"];
            }
        }

        private void ConfigureMesen(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mesen")
                return;

            BindFeature(coreSettings, "mesen_region", "mesen_region", "Auto");
            BindFeature(coreSettings, "mesen_aspect_ratio", "mesen_aspect_ratio", "Auto");
            BindBoolFeature(coreSettings, "mesen_hdpacks", "hd_packs", "enabled", "disabled");
            BindFeature(coreSettings, "mesen_ntsc_filter", "ntsc_filter", "Disabled");
            BindFeature(coreSettings, "mesen_palette", "palette", "Default");
            BindBoolFeature(coreSettings, "mesen_shift_buttons_clockwise", "rotate_buttons", "disabled", "enabled");
            BindBoolFeature(coreSettings, "mesen_fake_stereo", "fake_stereo", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mesen_nospritelimit", "mesen_nospritelimit", "enabled", "disabled");
            BindFeature(coreSettings, "mesen_overclock", "mesen_overclock", "None");
            BindBoolFeatureOn(coreSettings, "mesen_fdsautoinsertdisk", "mesen_fdsautoinsertdisk", "enabled", "disabled");
            BindBoolFeature(coreSettings, "mesen_fdsfastforwardload", "mesen_fdsfastforwardload", "enabled", "disabled");
            BindFeature(coreSettings, "mesen_controllerturbospeed", "mesen_nes_turbo", "Disabled");

            // Cropping
            if (SystemConfig.isOptSet("mesen_overscan_pixels_sides") && !string.IsNullOrEmpty(SystemConfig["mesen_overscan_pixels_sides"]))
            {
                string cropsides = SystemConfig["mesen_overscan_pixels_sides"].ToIntegerString() + "px";

                if (cropsides == "0px")
                {
                    coreSettings["mesen_overscan_left"] = "None";
                    coreSettings["mesen_overscan_right"] = "None";
                }
                else
                {
                    coreSettings["mesen_overscan_left"] = cropsides;
                    coreSettings["mesen_overscan_right"] = cropsides;
                }
            }
            else
            {
                coreSettings["mesen_overscan_left"] = "None";
                coreSettings["mesen_overscan_right"] = "None";
            }

            if (SystemConfig.isOptSet("mesen_overscan_pixels_topdown") && !string.IsNullOrEmpty(SystemConfig["mesen_overscan_pixels_topdown"]))
            {
                string croptopdown = SystemConfig["mesen_overscan_pixels_topdown"].ToIntegerString() + "px";

                if (croptopdown == "0px")
                {
                    coreSettings["mesen_overscan_down"] = "None";
                    coreSettings["mesen_overscan_up"] = "None";
                }
                else
                {
                    coreSettings["mesen_overscan_down"] = croptopdown;
                    coreSettings["mesen_overscan_up"] = croptopdown;
                }
            }
            else
            {
                coreSettings["mesen_overscan_down"] = "None";
                coreSettings["mesen_overscan_up"] = "None";
            }

            // Controls
            BindFeature(retroarchConfig, "input_libretro_device_p1", "mesen_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "mesen_controller2", "1");
            if (SystemConfig["mesen_controller2"] == "770")
                retroarchConfig["input_player2_mouse_index"] = "0";
            BindBoolFeature(retroarchConfig, "input_overlay_show_mouse_cursor", "ShowCursor", "true", "false");

            SetupLightGuns(retroarchConfig, "262", core, 2);
        }

        private void ConfigureMesenS(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mesen-s")
                return;

            // Game Boy model of the system (Auto runs Game Boy games as SGB or GBC)
            if (system == "gb")
                coreSettings["mesen-s_gbmodel"] = "Game Boy";
            else if (system == "gbc")
                coreSettings["mesen-s_gbmodel"] = "Game Boy Color";
            else if (system == "sgb")
            {
                // SGB2 needs SGB2.sfc, SGB1 is used when only SGB1.sfc is present
                string biosPath = AppConfig.GetFullPath("bios");
                bool sgb2 = File.Exists(Path.Combine(biosPath, "SGB2.sfc")) || !File.Exists(Path.Combine(biosPath, "SGB1.sfc"));
                coreSettings["mesen-s_gbmodel"] = "Super Game Boy";
                coreSettings["mesen-s_sgb2"] = sgb2 ? "enabled" : "disabled";
            }

            // Controls : multitap in port 2 from player 3, as with snes9x
            BindFeature(retroarchConfig, "input_libretro_device_p1", "mesen_controller1", "1");
            if (SystemConfig.isOptSet("mesen_controller2"))
                BindFeature(retroarchConfig, "input_libretro_device_p2", "mesen_controller2", "1");
            else
                retroarchConfig["input_libretro_device_p2"] = this.Controllers.Count > 2 ? "513" : "1";
            if (SystemConfig["mesen_controller2"] == "770")
                retroarchConfig["input_player2_mouse_index"] = "0";

            SetupLightGuns(retroarchConfig, "262", core, 2);
        }

        private void ConfigureMupen64(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mupen64plus_next" && core != "mupen64plus_next_gles3")
                return;

            if (system == "n64dd")
            {
                // mupen64plus only reads bios\Mupen64plus\IPL.n64 : copy the selected IPL (Japanese by default, region of all retail disks)
                string biosPath = Path.Combine(AppConfig.GetFullPath("bios"), "Mupen64plus");
                string biosFileSource = Path.Combine(biosPath, SystemConfig.GetValueOrDefault("ipl_bios", "IPL_JAP.n64"));
                string biosFileTarget = Path.Combine(biosPath, "IPL.n64");

                if (File.Exists(biosFileSource))
                {
                    try { File.Copy(biosFileSource, biosFileTarget, true); }
                    catch { }
                }
            }

            coreSettings["mupen64plus-EnableLODEmulation"] = "True";
            coreSettings["mupen64plus-EnableCopyAuxToRDRAM"] = "True";
            coreSettings["mupen64plus-GLideN64IniBehaviour"] = "early";
            coreSettings["mupen64plus-parallel-rdp-native-tex-rect"] = "True";
            coreSettings["mupen64plus-parallel-rdp-synchronous"] = "True";
            coreSettings["mupen64plus-alt-map"] = "False";

            string rdpPlugin = "gliden64";

            if (Features.IsSupported("RDP_Plugin") && SystemConfig.isOptSet("RDP_Plugin") && !string.IsNullOrEmpty(SystemConfig["RDP_Plugin"]))
            {
                switch (SystemConfig["RDP_Plugin"])
                {
                    case "1":
                    case "true":
                    case "parallel":
                        rdpPlugin = "parallel";
                        break;
                    case "angrylion":
                        rdpPlugin = "angrylion";
                        break;
                    default:
                        rdpPlugin = "gliden64";
                        break;
                }
            }

            coreSettings["mupen64plus-rdp-plugin"] = rdpPlugin;

            // RSP : LLE for ParaLLEl-RDP, HLE for GLideN64 and Angrylion
            coreSettings["mupen64plus-rsp-plugin"] = (rdpPlugin == "parallel") ? "parallel" : "hle";

            BindFeature(coreSettings, "mupen64plus-cpucore", "mupen64plus-cpucore", "dynamic_recompiler");
            BindBoolFeature(coreSettings, "mupen64plus-Framerate", "mupen64plus_framerate", "Fullspeed", "Original");
            
            BindFeature(coreSettings, "mupen64plus-CountPerOp", "mupen64plus-CountPerOp", "0");
            BindFeature(coreSettings, "mupen64plus-virefresh", "mupen64plus-virefresh", "Auto");
            BindFeature(coreSettings, "mupen64plus-IgnoreTLBExceptions", "mupen64plus-IgnoreTLBExceptions", "False");

            // Overscan (Glide)
            bool cropEnabled = SystemConfig.isOptSet("mupen_CropOverscan")
                            && !string.IsNullOrEmpty(SystemConfig["mupen_CropOverscan"])
                            && SystemConfig["mupen_CropOverscan"] != "none";

            coreSettings["mupen64plus-EnableOverscan"] = cropEnabled ? "Enabled" : "Disabled";

            if (cropEnabled)
            {
                string crop = SystemConfig["mupen_CropOverscan"];
                var cropDict = new Dictionary<string, string>()
                {
                    { "t" , "0" },
                    { "b" , "0" },
                    { "l" , "0" },
                    { "r" , "0" }
                };

                foreach (var part in crop.Split('_'))
                {
                    if (part.Length < 2)
                        continue;

                    string key = part.Substring(0, 1);
                    string value = part.Substring(1);

                    if (cropDict.ContainsKey(key))
                        cropDict[key] = value;
                }

                coreSettings["mupen64plus-OverscanBottom"] = cropDict["b"];
                coreSettings["mupen64plus-OverscanLeft"] = cropDict["l"];
                coreSettings["mupen64plus-OverscanRight"] = cropDict["r"];
                coreSettings["mupen64plus-OverscanTop"] = cropDict["t"];
            }
            else
            {
                coreSettings["mupen64plus-OverscanBottom"] = "0";
                coreSettings["mupen64plus-OverscanLeft"] = "0";
                coreSettings["mupen64plus-OverscanRight"] = "0";
                coreSettings["mupen64plus-OverscanTop"] = "0";
            }

            // Performance presets
            if (SystemConfig.isOptSet("PerformanceMode") && SystemConfig.getOptBoolean("PerformanceMode"))
            {
                coreSettings["mupen64plus-EnableCopyColorToRDRAM"] = "Off";
                coreSettings["mupen64plus-EnableCopyDepthToRDRAM"] = "Off";
                coreSettings["mupen64plus-EnableFBEmulation"] = "False";
                coreSettings["mupen64plus-HybridFilter"] = "False";
                coreSettings["mupen64plus-BackgroundMode"] = "OnePiece";
                coreSettings["mupen64plus-EnableLegacyBlending"] = "True";
                coreSettings["mupen64plus-txFilterIgnoreBG"] = "True";
            }
            else
            {
                coreSettings["mupen64plus-EnableCopyColorToRDRAM"] = "TripleBuffer";
                coreSettings["mupen64plus-EnableCopyDepthToRDRAM"] = "Software";
                coreSettings["mupen64plus-EnableFBEmulation"] = "True";
                coreSettings["mupen64plus-HybridFilter"] = "True";
                coreSettings["mupen64plus-BackgroundMode"] = "Stripped";
                coreSettings["mupen64plus-EnableLegacyBlending"] = "False";
                coreSettings["mupen64plus-txFilterIgnoreBG"] = "False";
            }

            if (SystemConfig.isOptSet("mupen64plus_EnableCopyColorToRDRAM") && !string.IsNullOrEmpty(SystemConfig["mupen64plus_EnableCopyColorToRDRAM"]))
                coreSettings["mupen64plus-EnableCopyColorToRDRAM"] = SystemConfig["mupen64plus_EnableCopyColorToRDRAM"];

            if (SystemConfig.getOptBoolean("mupen64plus_ThreadedRenderer"))
                coreSettings["mupen64plus-ThreadedRenderer"] = "True";
            else
                coreSettings["mupen64plus-ThreadedRenderer"] = "False";

            // Hi Res textures methods
            string texturePack = SystemConfig.isOptSet("TexturesPack") ? SystemConfig["TexturesPack"] : "disabled";

            switch (texturePack)
            {
                case "legacy":
                    coreSettings["mupen64plus-EnableTextureCache"] = "True";
                    coreSettings["mupen64plus-txHiresEnable"] = "True";
                    coreSettings["mupen64plus-txCacheCompression"] = "True";
                    coreSettings["mupen64plus-txHiresFullAlphaChannel"] = "False";
                    coreSettings["mupen64plus-EnableEnhancedTextureStorage"] = "False";
                    coreSettings["mupen64plus-EnableEnhancedHighResStorage"] = "False";
                    break;

                case "cache":
                    coreSettings["mupen64plus-EnableTextureCache"] = "True";
                    coreSettings["mupen64plus-txHiresEnable"] = "True";
                    coreSettings["mupen64plus-txCacheCompression"] = "True";
                    coreSettings["mupen64plus-txHiresFullAlphaChannel"] = "True";
                    coreSettings["mupen64plus-EnableEnhancedTextureStorage"] = "True";
                    coreSettings["mupen64plus-EnableEnhancedHighResStorage"] = "True";
                    break;

                default:    // "disabled" or AUTO
                    coreSettings["mupen64plus-EnableTextureCache"] = "False";
                    coreSettings["mupen64plus-txHiresEnable"] = "False";
                    coreSettings["mupen64plus-txCacheCompression"] = "False";
                    coreSettings["mupen64plus-txHiresFullAlphaChannel"] = "False";
                    coreSettings["mupen64plus-EnableEnhancedTextureStorage"] = "False";
                    coreSettings["mupen64plus-EnableEnhancedHighResStorage"] = "False";
                    break;
            }

            // Widescreen (Glide)
            string widescreen = SystemConfig.isOptSet("mupen_Widescreen") ? SystemConfig["mupen_Widescreen"] : string.Empty;

            switch (widescreen)
            {
                case "1":
                case "true":
                case "adjusted":
                    coreSettings["mupen64plus-aspect"] = "16:9 adjusted";
                    retroarchConfig["aspect_ratio_index"] = "1";
                    SystemConfig["bezel"] = "none";
                    break;

                case "stretched":
                    coreSettings["mupen64plus-aspect"] = "16:9";
                    retroarchConfig["aspect_ratio_index"] = "1";
                    SystemConfig["bezel"] = "none";
                    break;

                default:                // "", "0", "none"
                    coreSettings["mupen64plus-aspect"] = "4:3";
                    break;
            }

            // Player packs
            BindFeature(coreSettings, "mupen64plus-pak1", "mupen64plus-pak1", "memory");
            BindFeature(coreSettings, "mupen64plus-pak2", "mupen64plus-pak2", "none");
            BindFeature(coreSettings, "mupen64plus-pak3", "mupen64plus-pak3", "none");
            BindFeature(coreSettings, "mupen64plus-pak4", "mupen64plus-pak4", "none");

            // Glide
            BindFeature(coreSettings, "mupen64plus-txEnhancementMode", "Texture_Enhancement", "None");
            BindFeature(coreSettings, "mupen64plus-43screensize", "43screensize", "640x480");
            BindFeature(coreSettings, "mupen64plus-169screensize", "169screensize", "960x540");
            BindFeature(coreSettings, "mupen64plus-BilinearMode", "BilinearMode", "3point");
            BindFeature(coreSettings, "mupen64plus-MultiSampling", "MultiSampling", "0");
            BindFeature(coreSettings, "mupen64plus-txFilterMode", "Texture_filter", "None");
            BindBoolFeature(coreSettings, "mupen64plus-EnableTexCoordBounds", "mupen64plus-EnableTexCoordBounds", "True", "False");
            BindFeature(coreSettings, "mupen64plus-EnableNativeResTexrects", "mupen64plus-EnableNativeResTexrects", "Disabled");
            BindFeature(coreSettings, "mupen64plus-EnableNativeResFactor", "mupen64plus-EnableNativeResFactor", "0");
            BindFeature(coreSettings, "mupen64plus-EnableN64DepthCompare", "mupen64plus-EnableN64DepthCompare", "False");
            BindFeature(coreSettings, "mupen64plus-CorrectTexrectCoords", "mupen64plus-CorrectTexrectCoords", "Off");
            BindFeature(coreSettings, "mupen64plus-FXAA", "mupen64plus-FXAA", "0");
            BindFeature(coreSettings, "mupen64plus-RDRAMImageDitheringMode", "mupen64plus-RDRAMImageDitheringMode", "False");
            BindBoolFeature(coreSettings, "mupen64plus-EnableHWLighting", "mupen64plus-EnableHWLighting", "True", "False");

            // Parallel
            BindFeature(coreSettings, "mupen64plus-parallel-rdp-deinterlace-method", "mupen64plus-parallel-rdp-deinterlace-method", "Bob");
            BindBoolFeatureOn(coreSettings, "mupen64plus-parallel-rdp-dither-filter", "mupen64plus-parallel-rdp-dither-filter", "True", "False");
            BindBoolFeatureOn(coreSettings, "mupen64plus-parallel-rdp-divot-filter", "mupen64plus-parallel-rdp-divot-filter", "True", "False");
            BindFeature(coreSettings, "mupen64plus-parallel-rdp-downscaling", "mupen64plus-parallel-rdp-downscaling", "disable");
            BindBoolFeatureOn(coreSettings, "mupen64plus-parallel-rdp-gamma-dither", "mupen64plus-parallel-rdp-gamma-dither", "True", "False");
            BindBoolFeature(coreSettings, "mupen64plus-parallel-rdp-native-texture-lod", "mupen64plus-parallel-rdp-native-texture-lod", "True", "False");
            BindFeatureSlider(coreSettings, "mupen64plus-parallel-rdp-overscan", "mupen64plus-parallel-rdp-overscan", "0");
            BindBoolFeature(coreSettings, "mupen64plus-parallel-rdp-super-sampled-read-back", "mupen64plus-parallel-rdp-super-sampled-read-back", "True", "False");
            BindBoolFeatureOn(coreSettings, "mupen64plus-parallel-rdp-super-sampled-read-back-dither", "mupen64plus-parallel-rdp-super-sampled-read-back-dither", "True", "False");
            BindFeature(coreSettings, "mupen64plus-parallel-rdp-upscaling", "mupen64plus-parallel-rdp-upscaling", "1x");
            BindBoolFeatureOn(coreSettings, "mupen64plus-parallel-rdp-vi-aa", "mupen64plus-parallel-rdp-vi-aa", "True", "False");
            BindBoolFeatureOn(coreSettings, "mupen64plus-parallel-rdp-vi-bilinear", "mupen64plus-parallel-rdp-vi-bilinear", "True", "False");

            // Angrylion
            BindFeature(coreSettings, "mupen64plus-angrylion-vioverlay", "mupen64plus-angrylion-vioverlay", "Filtered");
            BindFeature(coreSettings, "mupen64plus-angrylion-sync", "mupen64plus-angrylion-sync", "Low");
            BindBoolFeature(coreSettings, "mupen64plus-angrylion-overscan", "mupen64plus-angrylion-overscan", "enabled", "disabled");

            // Controls
            BindFeatureSlider(coreSettings, "mupen64plus-astick-deadzone", "mupen64plus_stick_deadzone", "15");
            BindFeatureSlider(coreSettings, "mupen64plus-astick-sensitivity", "mupen64plus_stick_sensitivity", "100");
        }

        private void ConfigureMelonDS(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "melonds")
                return;

            BindBoolFeature(coreSettings, "melonds_boot_directly", "nds_boot", "disabled", "enabled");
            BindFeature(coreSettings, "melonds_console_mode", "nds_console", "DS");

            if (SystemConfig.isOptSet("melonds_screen_layout") && (SystemConfig["melonds_screen_layout"] == "Hybrid Top" || SystemConfig["melonds_screen_layout"] == "Hybrid Bottom"))
            {
                coreSettings["melonds_screen_layout"] = SystemConfig["melonds_screen_layout"];
                BindFeature(coreSettings, "melonds_hybrid_small_screen", "melonds_hybrid_small_screen", "Bottom");
            }
            else
                BindFeature(coreSettings, "melonds_screen_layout", "melonds_screen_layout", "Top/Bottom");

            BindBoolFeature(coreSettings, "melonds_opengl_renderer", "melonds_opengl_renderer", "disabled", "enabled");
            BindFeature(coreSettings, "melonds_opengl_resolution", "melonds_opengl_resolution", "1x native (256x192)");
            BindFeature(coreSettings, "melonds_hybrid_ratio", "melonds_hybrid_ratio", "3");
            BindFeature(coreSettings, "melonds_touch_mode", "melonds_touch_mode", "Joystick");
            BindFeature(coreSettings, "melonds_mic_input", "melonds_mic_input", "Blow Noise");
            BindFeatureSlider(coreSettings, "melonds_screen_gap", "melonds_screengap", "0");
        }

        private void ConfigureMelonDSds(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "melondsds")
                return;

            // nand region
            string nand = "/auto";
            if (SystemConfig.isOptSet("melondsds_nandregion") && !string.IsNullOrEmpty(SystemConfig["melondsds_nandregion"]) && !SystemConfig["melondsds_nandregion"].Equals("AUTO", StringComparison.OrdinalIgnoreCase))
            {
                string region = SystemConfig["melondsds_nandregion"].ToLowerInvariant();
                string biosPath = AppConfig.GetFullPath("bios");
                var nandFiles = Directory.GetFiles(biosPath, "dsi_nand*.bin");

                if (nandFiles.Length > 0)
                {
                    foreach (var file in nandFiles)
                    {
                        string nandFile = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                        if (nandFile.Contains(region))
                        {
                            nand = Path.GetFileName(file);
                            break;
                        }
                    }
                }
            }
            coreSettings["melonds_dsi_nand_path"] = nand;

            // Audio
            BindFeature(coreSettings, "melonds_audio_bitdepth", "melondsds_audio_depth", "auto");
            BindFeature(coreSettings, "melonds_audio_interpolation", "melondsds_audio_interpolation", "disabled");
            
            // CPU
            BindBoolFeatureOn(coreSettings, "melonds_jit_enable", "melondsds_jit", "enabled", "disabled");

            // Screen
            BindFeature(coreSettings, "melonds_show_cursor", "melondsds_cursor_mode", "touching");
            coreSettings["melonds_cursor_timeout"] = "3";
            BindFeature(coreSettings, "melonds_touch_mode", "melondsds_touch_mode", "auto");
            BindFeature(coreSettings, "melonds_hybrid_ratio", "melondsds_hybrid_ratio", "3");
            BindFeature(coreSettings, "melonds_hybrid_small_screen", "melondsds_hybrid_smallscreen", "both");
            BindFeatureSlider(coreSettings, "melonds_screen_gap", "melonds_screengap", "0");
            BindBoolFeature(coreSettings, "melonds_show_current_layout", "melonds_show_current_layout", "enabled", "disabled");
            BindBoolFeature(coreSettings, "melonds_sysfile_mode", "melondsds_bios", "builtin", "native");

            coreSettings["melonds_number_of_screen_layouts"] = "2";

            BindFeature(coreSettings, "melonds_screen_layout1", "melondsds_screen_layout1", "top-bottom");
            BindFeature(coreSettings, "melonds_screen_layout2", "melondsds_screen_layout2", "right-left");

            BindFeatureSlider(coreSettings, "melonds_secondary_screen_scale", "melondsds_secondary_screen_scale", "100");
            BindFeature(coreSettings, "melonds_secondary_screen_filtering", "melondsds_secondary_screen_filtering", "nearest");

            // Firmware
            BindFeature(coreSettings, "melonds_firmware_language", "melondsds_language", "auto");
            BindFeature(coreSettings, "melonds_console_mode", "melondsds_console", "auto");
            BindBoolFeature(coreSettings, "melonds_boot_mode", "melondsds_boot", "native", "direct");

            // Auto console mode can switch to DSi for DSi-exclusive games: both firmwares must be set
            coreSettings["melonds_firmware_dsi_path"] = "dsi_firmware.bin";
            coreSettings["melonds_firmware_nds_path"] = "firmware.bin";

            coreSettings["melonds_dsi_sdcard_readonly"] = "disabled";
            coreSettings["melonds_dsi_sdcard_sync_sdcard_to_host"] = "disabled";
            coreSettings["melonds_homebrew_sdcard"] = "enabled";
            coreSettings["melonds_homebrew_readonly"] = "disabled";
            coreSettings["melonds_homebrew_sync_sdcard_to_host"] = "disabled";

            // VIDEO
            BindBoolFeatureOn(coreSettings, "melonds_render_mode", "melondsds_renderer", "opengl", "software");
            if (coreSettings["melonds_render_mode"] == "opengl" && SystemConfig.getOptBoolean("melondsds_compute"))
                coreSettings["melonds_render_mode"] = "compute";
            BindFeature(coreSettings, "melonds_opengl_resolution", "melondsds_resolution", "1");
            BindBoolFeature(coreSettings, "melonds_opengl_better_polygons", "melondsds_polygon", "enabled", "disabled");
            BindFeature(coreSettings, "melonds_opengl_filtering", "melondsds_filter", "nearest");
            BindBoolFeatureOn(coreSettings, "melonds_threaded_renderer", "melonds_threaded_renderer", "enabled", "disabled");

            // Microphone
            BindFeature(coreSettings, "melonds_mic_input", "melonds_mic_input", "blow");
            BindFeature(coreSettings, "melonds_mic_input_active", "melonds_mic_input_active", "hold");

            // Controls
            BindFeature(coreSettings, "melonds_joystick_cursor_deadzone", "melondsds_joystick_deadzone", "5");
            BindFeature(coreSettings, "melonds_joystick_cursor_maxspeed", "melondsds_joystick_maxspeed", "3");
            BindFeature(coreSettings, "melonds_joystick_cursor_response", "melondsds_joystick_response", "200");
            BindFeature(coreSettings, "melonds_joystick_cursor_speedup", "melondsds_joystick_speedup", "200");
        }

        private void ConfigureMelonDSdsSplitscreen(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "melondsds_splitscreen")
                return;

            // Preselection of the player selection screen shown at launch
            BindFeature(coreSettings, "melonds_splitscreen_player_count", "melondsds_splitscreen_players", "2");
            BindFeature(coreSettings, "melonds_splitscreen_link_mode", "melondsds_splitscreen_mode", "multicard");

            // Same option keys as melondsds: always write them so values from the nds system are not reused
            // DS Download Play requires native BIOS and bootable firmware
            BindBoolFeature(coreSettings, "melonds_sysfile_mode", "melondsds_bios", "builtin", "native");
            coreSettings["melonds_firmware_nds_path"] = "firmware.bin";
            BindFeature(coreSettings, "melonds_firmware_language", "melondsds_language", "auto");

            // JIT is experimental with several consoles: off by default (enabled by default for melondsds)
            BindBoolFeature(coreSettings, "melonds_jit_enable", "melondsds_jit", "enabled", "disabled");

            // Audio
            BindFeature(coreSettings, "melonds_audio_bitdepth", "melondsds_audio_depth", "auto");
            BindFeature(coreSettings, "melonds_audio_interpolation", "melondsds_audio_interpolation", "disabled");
        }

        private void ConfiguremGBA(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mgba")
                return;

            // Super Game Boy for every game of the sgb system
            BindFeature(coreSettings, "mgba_gb_model", "mgba_gb_model", system == "sgb" ? "Super Game Boy" : "Autodetect");

            // SGB boot ROM : the core reads sgb_bios.bin, reuse sgb_boot.bin when only this one is present
            string biosPath = AppConfig.GetFullPath("bios");
            if (system == "sgb" && !string.IsNullOrEmpty(biosPath))
            {
                string target = Path.Combine(biosPath, "sgb_bios.bin");
                string source = Path.Combine(biosPath, "sgb_boot.bin");
                if (!File.Exists(target) && File.Exists(source))
                {
                    try { File.Copy(source, target); }
                    catch (Exception ex) { SimpleLogger.Instance.Error("[mGBA] Failed to copy sgb_bios.bin: " + ex.Message); }
                }
            }

            BindBoolFeature(coreSettings, "mgba_skip_bios", "mgba_skip_bios", "ON", "OFF");
            BindBoolFeature(coreSettings, "mgba_force_gbp", "mgba_force_gbp", "ON", "OFF");
            BindFeature(coreSettings, "mgba_gb_colors", "mgba_gb_colors", "Grayscale");
            BindFeature(coreSettings, "mgba_interframe_blending", "mgba_interframe_blending", "OFF");
            BindFeature(coreSettings, "mgba_color_correction", "mgba_color_correction", "OFF");

            if (system == "sgb")
                BindBoolFeatureOn(coreSettings, "mgba_sgb_borders", "mgba_sgb_borders", "ON", "OFF");

            // Audio Filter
            if (Features.IsSupported("mgba_audio_low_pass_filter"))
            {
                if (SystemConfig.isOptSet("mgba_audio_low_pass_filter") && SystemConfig["mgba_audio_low_pass_filter"].ToIntegerString() != "0")
                {
                    coreSettings["mgba_audio_low_pass_filter"] = "enabled";
                    coreSettings["mgba_audio_low_pass_range"] = SystemConfig["mgba_audio_low_pass_filter"].ToIntegerString();
                }
                else
                {
                    coreSettings["mgba_audio_low_pass_filter"] = "disabled";
                    coreSettings["mgba_audio_low_pass_range"] = "60";
                }
            }
        }

        private void ConfiguremGBASplit(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mgba_splitscreen")
                return;

            BindFeature(coreSettings, "splitscreen_players", "splitscreen_players", "2");
            BindFeature(coreSettings, "splitscreen_audio", "splitscreen_audio", "player 1");
            BindFeature(coreSettings, "splitscreen_focus_player", "splitscreen_focus_player", "1");
            BindBoolFeature(coreSettings, "splitscreen_fs_assist", "splitscreen_fs_assist", "on", "off");
            BindBoolFeatureOn(coreSettings, "splitscreen_overlays", "splitscreen_overlays", "on", "off");
            BindFeature(coreSettings, "splitscreen_layout", "splitscreen_layout", "auto");
            BindBoolFeatureOn(coreSettings, "splitscreen_audio_low_pass", "splitscreen_audio_low_pass", "on", "off");
            BindBoolFeatureOn(coreSettings, "splitscreen_audio_limiter", "splitscreen_audio_limiter", "on", "off");
        }

        private void ConfigureMrBoom(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "mrboom")
                return;

            BindFeature(coreSettings, "mrboom-aspect", "mrboom_aspect", "Native");
            BindFeature(coreSettings, "mrboom-levelselect", "mrboom_levelselect", "Normal");
            BindFeature(coreSettings, "mrboom-teammode", "mrboom_teammode", "Selfie");
        }

        private void ConfigureNeocd(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "neocd")
                return;

            coreSettings["neocd_per_content_saves"] = "On";

            BindFeature(coreSettings, "neocd_bios", "neocd_bios", "neocd_z.rom (CDZ)");
            BindBoolFeature(coreSettings, "neocd_cdspeedhack", "neocd_cdspeedhack", "On", "Off");
            BindBoolFeatureOn(coreSettings, "neocd_loadskip", "neocd_loadskip", "On", "Off");
            BindFeature(coreSettings, "neocd_region", "neocd_region", "USA");
            BindFeature(coreSettings, "neocd_cpu_overclock", "neocd_cpu_overclock", "100%");
            BindFeature(coreSettings, "neocd_aspect_ratio", "neocd_aspect_ratio", "1:1 PAR");
        }

        private void ConfigureNestopia(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "nestopia")
                return;

            if (SystemConfig.isOptSet("nestopia_cropoverscan") && !string.IsNullOrEmpty(SystemConfig["nestopia_cropoverscan"]))
            {
                if (SystemConfig["nestopia_cropoverscan"] == "none")
                {
                    coreSettings["nestopia_overscan_h_left"] = "0";
                    coreSettings["nestopia_overscan_h_right"] = "0";
                    coreSettings["nestopia_overscan_v_bottom"] = "0";
                    coreSettings["nestopia_overscan_v_top"] = "0";
                }
                else
                {
                    string crop = SystemConfig["nestopia_cropoverscan"];
                    var cropDict = new Dictionary<string, string>()
                    {
                        { "t" , "8" },
                        { "b" , "8" },
                        { "l" , "0" },
                        { "r" , "0" }
                    };

                    foreach (var part in crop.Split('_'))
                    {
                        string key = part.Substring(0, 1);
                        string value = part.Substring(1);

                        cropDict[key] = value;
                    }

                    coreSettings["nestopia_overscan_h_left"] = cropDict["l"];
                    coreSettings["nestopia_overscan_h_right"] = cropDict["r"];
                    coreSettings["nestopia_overscan_v_bottom"] = cropDict["b"];
                    coreSettings["nestopia_overscan_v_top"] = cropDict["t"];
                }
            }
            else
            {
                coreSettings["nestopia_overscan_h_left"] = "0";
                coreSettings["nestopia_overscan_h_right"] = "0";
                coreSettings["nestopia_overscan_v_bottom"] = "8";
                coreSettings["nestopia_overscan_v_top"] = "8";
            }

            BindBoolFeature(coreSettings, "nestopia_nospritelimit", "nestopia_nospritelimit", "enabled", "disabled");
            BindFeature(coreSettings, "nestopia_palette", "nestopia_palette", "consumer");
            BindFeature(coreSettings, "nestopia_blargg_ntsc_filter", "nestopia_blargg_ntsc_filter", "disabled");
            BindFeature(coreSettings, "nestopia_aspect", "nestopia_aspect", "auto");
            BindFeature(coreSettings, "nestopia_ram_power_state", "nestopia_ram_power_state", "0x00");

            // Region: the REGION feature (nestopia_favored_system) forces the system, auto lets the game decide
            coreSettings["nestopia_favored_system"] = "ntsc";
            BindFeature(coreSettings, "nestopia_force_system", "nestopia_favored_system", "auto");

            // Audio
            BindBoolFeature(coreSettings, "nestopia_audio_filter", "nestopia_audio_filter", "enabled", "disabled");
            BindBoolFeature(coreSettings, "nestopia_dmc_pop_reducer", "nestopia_dmc_pop_reducer", "enabled", "disabled");

            // Controls
            BindBoolFeature(coreSettings, "nestopia_show_crosshair", "nestopia_show_crosshair", "enabled", "disabled");
            BindFeature(coreSettings, "nestopia_select_adapter", "nestopia_select_adapter", "auto");
            BindBoolFeature(coreSettings, "nestopia_button_shift", "rotate_buttons", "disabled", "enabled");
            BindFeature(coreSettings, "nestopia_turbo_pulse", "nestopia_turbo_pulse", "2");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "nestopia_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "nestopia_controller2", "1");

            coreSettings["nestopia_zapper_device"] = "lightgun";
            SetupLightGuns(retroarchConfig, "262", core, 2);
        }

        private void ConfigureNoods(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "noods")
                return;

            BindFeature(coreSettings, "noods_screenArrangement", "noods_screenArrangement", "Automatic");
            BindFeature(coreSettings, "noods_screenSizing", "noods_screenSizing", "Even");
            BindFeature(coreSettings, "noods_screenRotation", "noods_screenRotation", "Normal");
            BindFeature(coreSettings, "noods_screenGap", "noods_screenGap", "None");
            BindBoolFeature(coreSettings, "noods_fpsLimiter", "noods_fpsLimiter", "enabled", "disabled");
            BindBoolFeature(coreSettings, "noods_highRes3D", "noods_highRes3D", "enabled", "disabled");
            BindFeature(coreSettings, "noods_screenFilter", "noods_screenFilter", "Nearest");
            BindFeature(coreSettings, "noods_dsiMode", "noods_dsiMode", "disabled");
            BindBoolFeature(coreSettings, "noods_directBoot", "noods_directBoot", "disabled", "enabled");
            BindBoolFeatureOn(coreSettings, "noods_touchCursor", "noods_touchCursor", "enabled", "disabled");
            BindFeature(coreSettings, "noods_touchMode", "noods_touchMode", "Auto");
            BindFeature(coreSettings, "noods_micInputMode", "noods_micInputMode", "Silence");
            BindFeature(coreSettings, "noods_micButtonMode", "noods_micButtonMode", "Toggle");
            BindFeature(coreSettings, "noods_swapScreenMode", "noods_swapScreenMode", "Toggle");
        }

        private void ConfigureNp2kai(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "np2kai")
                return;

            // Emulated hardware
            BindFeature(coreSettings, "np2kai_model", "np2kai_model", "PC-9801VX");
            BindFeature(coreSettings, "np2kai_ExMemory", "np2kai_ExMemory", "3");
            BindFeature(coreSettings, "np2kai_cpu_feature", "np2kai_cpu_feature", "Intel 80386");
            BindFeature(coreSettings, "np2kai_clk_mult", "np2kai_clk_mult", "4");
            BindBoolFeature(coreSettings, "np2kai_FastMC", "np2kai_FastMC", "ON", "OFF");
            BindFeature(coreSettings, "np2kai_drive", "np2kai_drive", "FDD2");

            // Audio
            BindFeature(coreSettings, "np2kai_SNDboard", "np2kai_SNDboard", "PC9801-86");

            // Controls
            BindFeature(coreSettings, "np2kai_joymode", "np2kai_joymode", "OFF");
            BindFeature(coreSettings, "np2kai_stick2mouse", "np2kai_stick2mouse", "R-stick");
            BindFeature(coreSettings, "np2kai_keyboard", "np2kai_keyboard", "Ja");
            BindFeature(coreSettings, "np2kai_joynp2menu", "np2kai_joynp2menu", "L2");
        }

        private void ConfigureO2em(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "o2em")
                return;

            coreSettings["o2em_vkbd_transparency"] = "25";

            // Emulated Hardware
            if (Features.IsSupported("o2em_bios"))
            {
                if (SystemConfig.isOptSet("o2em_bios"))
                    coreSettings["o2em_bios"] = SystemConfig["o2em_bios"];
                else if (system == "videopacplus")
                    coreSettings["o2em_bios"] = "g7400.bin";
                else
                    coreSettings["o2em_bios"] = "o2rom.bin";
            }

            BindFeature(coreSettings, "o2em_region", "o2em_region", "auto");
            BindBoolFeature(coreSettings, "o2em_swap_gamepads", "o2em_swap_gamepads", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "o2em_crop_overscan", "o2em_crop_overscan", "enabled", "disabled");
            BindFeature(coreSettings, "o2em_mix_frames", "o2em_mix_frames", "disabled");

            // Audio Filter
            if (Features.IsSupported("o2em_low_pass_range"))
            {
                if (SystemConfig.isOptSet("o2em_low_pass_range") && SystemConfig["o2em_low_pass_range"].ToIntegerString() != "0")
                {
                    coreSettings["o2em_low_pass_filter"] = "enabled";
                    coreSettings["o2em_low_pass_range"] = SystemConfig["o2em_low_pass_range"].ToIntegerString();
                }
                else
                {
                    coreSettings["o2em_low_pass_filter"] = "disabled";
                    coreSettings["o2em_low_pass_range"] = "60";
                }
            }
        }

        private void ConfigureOpenLara(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "openlara")
                return;

            BindFeature(coreSettings, "openlara_framerate", "openlara_framerate", "60fps");
            BindFeature(coreSettings, "openlara_resolution", "openlara_resolution", "320x240");
        }

        static readonly List<KeyValuePair<string, string>> operaHacks = new List<KeyValuePair<string, string>>()
            {
                new KeyValuePair<string, string>("crashnburn", "hack_timing_1"),
                new KeyValuePair<string, string>("dinopark tycoon", "hack_timing_3"),
                new KeyValuePair<string, string>("microcosm", "hack_timing_5"),
                new KeyValuePair<string, string>("aloneinthedark", "hack_timing_6"),
                new KeyValuePair<string, string>("samuraishodown", "hack_graphics_step_y")
            };

        private void ConfigureOpera(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "opera")
                return;

            BindBoolFeatureOn(coreSettings, "opera_dsp_threaded", "opera_dsp_threaded", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "opera_high_resolution", "high_resolution", "enabled", "disabled");
            BindFeature(coreSettings, "opera_cpu_overclock", "cpu_overclock", "1.0x (12.50Mhz)");
            BindFeature(coreSettings, "opera_cd_speed", "opera_cd_speed", "2x");
            BindBoolFeature(coreSettings, "opera_swi_hle", "opera_swi_hle", "enabled", "disabled");

            // BIOS: panafz1.bin by default, else the first BIOS found, else the built-in Opera Boot
            string bios = SystemConfig["opera_bios"];
            if (string.IsNullOrEmpty(bios))
            {
                string biosPath = AppConfig.GetFullPath("bios");
                string[] operaBios = { "panafz1.bin", "panafz10.bin", "panafz1j.bin", "panafz10e-anvil.bin", "goldstar.bin", "sanyotry.bin", "panafz10-norsa.bin", "panafz1j-norsa.bin", "panafz10e-anvil-norsa.bin", "3do_arcade_saot.bin" };
                bios = operaBios.FirstOrDefault(b => File.Exists(Path.Combine(biosPath, b))) ?? "opera-boot-internal";
            }
            coreSettings["opera_bios"] = bios;

            // Kanji font ROM, required by some Japanese games
            BindFeature(coreSettings, "opera_font", "opera_font", "disabled");

            BindFeature(coreSettings, "opera_region", "opera_region", "ntsc");
            BindFeature(coreSettings, "opera_madam_matrix_engine", "opera_madam_matrix_engine", "hardware");

            // If ROM includes the word 'Disc', assume it's a multi disc game, and enable shared nvram if the option isn't set.
            if (Features.IsSupported("opera_nvram_storage"))
            {
                if (SystemConfig.isOptSet("opera_nvram_storage"))
                    coreSettings["opera_nvram_storage"] = SystemConfig["opera_nvram_storage"];
                else if (!string.IsNullOrEmpty(SystemConfig["rom"]) && SystemConfig["rom"].ToLower().Contains("disc"))
                    coreSettings["opera_nvram_storage"] = "shared";
                else
                    coreSettings["opera_nvram_storage"] = "per game";
            }

            // Controls
            BindFeature(coreSettings, "opera_active_devices", "active_devices", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "opera_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "opera_controller2", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p3", "opera_controller3", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p4", "opera_controller4", "1");
            if (SystemConfig["opera_controller2"] == "2")
                retroarchConfig["input_player2_mouse_index"] = "0";

            // Lightgun: 3DO lightgun (4), arcade lightgun (260) with the arcade BIOS only
            SetupLightGuns(retroarchConfig, bios == "3do_arcade_saot.bin" ? "260" : "4", core);
            BindBoolFeatureOn(coreSettings, "opera_hide_lightgun_crosshairs", "opera_lightgun_crosshair", "disabled", "enabled");
        }

        private void ConfigureParallelN64(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "parallel_n64")
                return;

            if (system == "n64dd")
            {
                coreSettings["parallel-n64-64dd-hardware"] = "enabled";

                // The core only reads bios\64DD_IPL.bin : copy the selected IPL (Japanese by default, region of all retail disks)
                string biosFileSource = Path.Combine(AppConfig.GetFullPath("bios"), "Mupen64plus", SystemConfig.GetValueOrDefault("ipl_bios", "IPL_JAP.n64"));
                string biosFileTarget = Path.Combine(AppConfig.GetFullPath("bios"), "64DD_IPL.bin");

                if (File.Exists(biosFileSource))
                {
                    try { File.Copy(biosFileSource, biosFileTarget, true); }
                    catch { }
                }
            }
            else
                coreSettings["parallel-n64-64dd-hardware"] = "disabled";

            // RDP plugin: ParaLLEl-RDP (Vulkan) by default, the core falls back to GLideN64 without Vulkan
            string gfxPlugin = SystemConfig.GetValueOrDefault("parallel_gfx_plugin", "parallel");
            coreSettings["parallel-n64-gfxplugin"] = gfxPlugin;

            // RSP plugin: LLE (cxd4) for Angrylion, otherwise core choice (ParaLLEl RSP with Vulkan, HLE with OpenGL)
            coreSettings["parallel-n64-rspplugin"] = gfxPlugin == "angrylion" ? "cxd4" : "auto";

            BindFeature(coreSettings, "parallel-n64-cpucore", "parallel_cpucore", "dynamic_recompiler");
            BindFeature(coreSettings, "parallel-n64-screensize", "parallel_resolution", "640x480");
            BindBoolFeature(coreSettings, "parallel-n64-aspectratiohint", "parallel_aspect", "widescreen", "normal");

            // Parallel options (the upscaling factor also applies to Angrylion, 4x max)
            BindFeature(coreSettings, "parallel-n64-upscaling", "parallel_upscaling", "1x");
            BindFeature(coreSettings, "parallel-n64-parallel-rdp-downscaling", "parallel_downsampling", "disable");
            BindBoolFeatureOn(coreSettings, "parallel-n64-parallel-rdp-gamma-dither", "parallel_gamma_dither", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "parallel-n64-parallel-rdp-divot-filter", "parallel_divot_filter", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "parallel-n64-parallel-rdp-vi-aa", "parallel_vi_aa", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "parallel-n64-parallel-rdp-vi-bilinear", "parallel_vi_bilinear", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "parallel-n64-parallel-rdp-dither-filter", "parallel_rdp_dither", "enabled", "disabled");
            BindBoolFeature(coreSettings, "parallel-n64-parallel-rdp-super-sampled-read-back", "parallel_ssaa_readback", "enabled", "disabled");
            BindBoolFeature(coreSettings, "parallel-n64-parallel-rdp-native-texture-lod", "parallel_native_lod", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "parallel-n64-parallel-rdp-overscan", "parallel_overscan", "0");

            // GLideN64 options (same features as mupen64plus_next where possible)
            BindFeature(coreSettings, "parallel-n64-gliden64-EnableNativeResFactor", "parallel_gliden64_nativeres", "0");
            BindFeature(coreSettings, "parallel-n64-gliden64-BilinearMode", "BilinearMode", "3point");
            BindFeature(coreSettings, "parallel-n64-gliden64-txFilterMode", "Texture_filter", "None");
            BindFeature(coreSettings, "parallel-n64-gliden64-MultiSampling", "MultiSampling", "0");
            BindFeature(coreSettings, "parallel-n64-gliden64-txEnhancementMode", "Texture_Enhancement", "None");
            BindBoolFeature(coreSettings, "parallel-n64-gliden64-FXAA", "parallel_gliden64_fxaa", "1", "0");

            // Glide64 options
            BindFeature(coreSettings, "parallel-n64-filtering", "parallel_filtering", "automatic");
            BindFeature(coreSettings, "parallel-n64-gfxplugin-accuracy", "parallel_gfx_accuracy", "veryhigh");

            // Angrylion options
            BindBoolFeatureOn(coreSettings, "parallel-n64-dithering", "parallel_dithering", "enabled", "disabled");
            BindFeature(coreSettings, "parallel-n64-angrylion-vioverlay", "parallel_angrylion_vioverlay", "Filtered");
            BindFeature(coreSettings, "parallel-n64-angrylion-sync", "parallel_angrylion_sync", "Low");
            BindBoolFeature(coreSettings, "parallel-n64-angrylion-overscan", "parallel_angrylion_overscan", "enabled", "disabled");

            // Controls
            BindFeatureSlider(coreSettings, "parallel-n64-astick-deadzone", "parallel_stick_deadzone", "15");
            BindFeatureSlider(coreSettings, "parallel-n64-astick-sensitivity", "parallel_stick_sensitivity", "100");
            BindFeature(coreSettings, "parallel-n64-pak1", "parallel_pak1", "none");
            BindFeature(coreSettings, "parallel-n64-pak2", "parallel_pak2", "none");
            BindFeature(coreSettings, "parallel-n64-pak3", "parallel_pak3", "none");
            BindFeature(coreSettings, "parallel-n64-pak4", "parallel_pak4", "none");
        }

        private void ConfigurePcsxRearmed(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "pcsx_rearmed")
                return;

            if (Features.IsSupported("neon_enhancement"))
            {
                switch (SystemConfig["neon_enhancement"])
                {
                    case "enabled":
                        coreSettings["pcsx_rearmed_neon_enhancement_enable"] = "enabled";
                        coreSettings["pcsx_rearmed_neon_enhancement_no_main"] = "disabled";
                        break;
                    case "enabled_with_speedhack":
                        coreSettings["pcsx_rearmed_neon_enhancement_enable"] = "enabled";
                        coreSettings["pcsx_rearmed_neon_enhancement_no_main"] = "enabled";
                        break;
                    default:
                        coreSettings["pcsx_rearmed_neon_enhancement_enable"] = "disabled";
                        coreSettings["pcsx_rearmed_neon_enhancement_no_main"] = "disabled";
                        break;
                }
            }

            BindBoolFeature(coreSettings, "pcsx_rearmed_display_fps_v2", "display_internal_fps", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx_rearmed_dithering", "pcsx_rearmed_dithering", "disabled", "enabled");
            BindFeatureSlider(coreSettings, "pcsx_rearmed_psxclock", "pcsx_rearmed_psxclock", "57");
            BindFeature(coreSettings, "pcsx_rearmed_region", "pcsx_rearmed_region", "auto");
            BindBoolFeatureOn(coreSettings, "pcsx_rearmed_show_bios_bootlogo", "pcsx_rearmed_show_bios_bootlogo", "disabled", "enabled");
            BindFeature(coreSettings, "pcsx_rearmed_spu_interpolation", "pcsx_rearmed_spu_interpolation", "simple");
            BindBoolFeature(coreSettings, "pcsx_rearmed_icache_emulation", "pcsx_rearmed_icache_emulation", "enabled", "disabled");
            BindBoolFeature(coreSettings, "pcsx_rearmed_memcard2", "pcsx_rearmed_memcard2", "enabled", "disabled");

            // Game fixes
            coreSettings["pcsx_rearmed_idiablofix"] = "disabled";
            coreSettings["pcsx_rearmed_pe2_fix"] = "disabled";
            coreSettings["pcsx_rearmed_inuyasha_fix"] = "disabled";
            coreSettings["pcsx_rearmed_gpu_peops_odd_even_bit"] = "disabled";
            coreSettings["pcsx_rearmed_gpu_peops_expand_screen_width"] = "disabled";
            coreSettings["pcsx_rearmed_gpu_peops_ignore_brightness"] = "disabled";
            coreSettings["pcsx_rearmed_gpu_peops_lazy_screen_update"] = "disabled";
            coreSettings["pcsx_rearmed_gpu_peops_repeated_triangles"] = "disabled";

            if (SystemConfig.isOptSet("pcsx_game_fixes") && SystemConfig["pcsx_game_fixes"] != "disabled")
            {
                var patchValue = SystemConfig["pcsx_game_fixes"];
                coreSettings[patchValue] = "enabled";
            }

            // Controls
            BindBoolFeature(coreSettings, "pcsx_rearmed_vibration", "pcsx_rearmed_vibration", "enabled", "disabled");

            for (int i = 1; i < 5; i++)
            {
                string cPlayerType = "pcsx_controller_p" + i;

                if (SystemConfig.isOptSet(cPlayerType) && !string.IsNullOrEmpty(SystemConfig[cPlayerType]))
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig[cPlayerType];
                else
                    retroarchConfig["input_libretro_device_p" + i] = "1";
            }
            if (SystemConfig["pcsx_controller_p2"] == "258")
                retroarchConfig["input_player2_mouse_index"] = "0";

            if (SystemConfig.isOptSet("pcsx_controller_p4") && !string.IsNullOrEmpty(SystemConfig["pcsx_controller_p4"]))
            {
                for (int i = 5; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["pcsx_controller_p4"];
                }
            }
            else
            {
                for (int i = 5; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            if (Controllers.Count > 5)
                coreSettings["pcsx_rearmed_multitap"] = "ports 1 and 2";
            else if (Controllers.Count > 2)
                coreSettings["pcsx_rearmed_multitap"] = "port 1";
            else
                coreSettings["pcsx_rearmed_multitap"] = "disabled";

            BindFeature(coreSettings, "pcsx_rearmed_crosshair1", "pcsx_rearmed_crosshair1", "disabled");
            BindFeature(coreSettings, "pcsx_rearmed_crosshair2", "pcsx_rearmed_crosshair2", "disabled");

            if (SystemConfig.isOptSet("psx_gunport2") && SystemConfig.getOptBoolean("psx_gunport2"))
                SetupLightGuns(retroarchConfig, "260", core, 2);
            else
                SetupLightGuns(retroarchConfig, "260", core);

            // Disable multitap for multiple guns
            if (SystemConfig.isOptSet("use_guns") && SystemConfig.getOptBoolean("use_guns"))
                coreSettings["pcsx_rearmed_multitap"] = "disabled";
        }

        private void ConfigurePd777(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "pd777")
                return;
        }

        private void ConfigurePicodrive(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "picodrive")
                return;

            coreSettings["picodrive_ramcart"] = "disabled";

            BindFeature(coreSettings, "picodrive_aspect", "core_aspect", "PAR");
            BindFeature(coreSettings, "picodrive_overclk68k", "overclk68k", "disabled");
            BindFeature(coreSettings, "picodrive_region", "region", "Auto");
            BindFeature(coreSettings, "picodrive_renderer", "renderer", "accurate");
            BindBoolFeatureOn(coreSettings, "picodrive_drc", "dynamic_recompiler", "enabled", "disabled");
            BindBoolFeature(coreSettings, "picodrive_input1", "md_3buttons", "3 button pad", "6 button pad");
            BindBoolFeature(coreSettings, "picodrive_input2", "md_3buttons", "3 button pad", "6 button pad");
            BindBoolFeature(coreSettings, "picodrive_smsfm", "picodrive_smsfm", "on", "off");
            BindFeature(coreSettings, "picodrive_smsmapper", "picodrive_smsmapper", "Auto");
            BindBoolFeature(coreSettings, "picodrive_sprlim", "picodrive_nospritelimit", "enabled", "disabled");

            if (system == "mastersystem")
                coreSettings["picodrive_smstype"] = "Master System";
            else if (system == "gamegear")
                coreSettings["picodrive_smstype"] = "Game Gear";
            else if (system == "sg1000")
                coreSettings["picodrive_smstype"] = "SG-1000";
            else
                coreSettings["picodrive_smstype"] = "Auto";

            // Audio Filter
            if (Features.IsSupported("gen_audio_filter"))
            {
                if (SystemConfig.isOptSet("gen_audio_filter") && SystemConfig["gen_audio_filter"].ToIntegerString() != "0")
                {
                    coreSettings["picodrive_audio_filter"] = "low-pass";
                    coreSettings["picodrive_lowpass_range"] = SystemConfig["gen_audio_filter"].ToIntegerString();
                }
                else
                {
                    coreSettings["picodrive_audio_filter"] = "disabled";
                    coreSettings["picodrive_lowpass_range"] = "60";
                }
            }
        }

        private void ConfigurePlaydiaEmu(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "playdiaemu")
                return;

            BindBoolFeature(coreSettings, "playdiaemu_swap_ab", "playdiaemu_swap_ab", "enabled", "disabled");
            coreSettings["playdiaemu_debug_logging"] = "disabled";
        }

        private void ConfigurePocketCDG(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "pocketcpg")
                return;
        }

        private void ConfigurePokeMini(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "pokemini")
                return;

            BindFeature(coreSettings, "pokemini_video_scale", "pokemini_video_scale", "4x");
            BindFeature(coreSettings, "pokemini_palette", "pokemini_palette", "Default");
            BindFeatureSlider(coreSettings, "pokemini_lcdcontrast", "pokemini_lcdcontrast", "64");
            BindFeatureSlider(coreSettings, "pokemini_lcdbright", "pokemini_lcdbright", "0");
            BindBoolFeatureOn(coreSettings, "pokemini_60hz_mode", "pokemini_60hz_mode", "enabled", "disabled");

            // Audio Filter
            if (Features.IsSupported("pokemini_lowpass_filter"))
            {
                if (SystemConfig.isOptSet("pokemini_lowpass_filter") && SystemConfig["pokemini_lowpass_filter"].ToIntegerString() != "0")
                {
                    coreSettings["pokemini_lowpass_filter"] = "enabled";
                    coreSettings["pokemini_lowpass_range"] = SystemConfig["pokemini_lowpass_filter"].ToIntegerString();
                }
                else
                {
                    coreSettings["pokemini_lowpass_filter"] = "disabled";
                    coreSettings["pokemini_lowpass_range"] = "60";
                }
            }

            // Rumble and screen shaking setting
            if (Features.IsSupported("pokemini_rumble"))
            {
                switch (SystemConfig["pokemini_rumble"])
                {
                    case "all_off":
                        coreSettings["pokemini_rumble_lv"] = "0";
                        coreSettings["pokemini_screen_shake_lv"] = "0";
                        break;
                    case "no_rumble_low":
                        coreSettings["pokemini_rumble_lv"] = "0";
                        coreSettings["pokemini_screen_shake_lv"] = "1";
                        break;
                    case "no_rumble_high":
                        coreSettings["pokemini_rumble_lv"] = "0";
                        coreSettings["pokemini_screen_shake_lv"] = "3";
                        break;
                    case "rumble_low":
                        coreSettings["pokemini_rumble_lv"] = "2";
                        coreSettings["pokemini_screen_shake_lv"] = "0";
                        break;
                    case "rumble_medium":
                        coreSettings["pokemini_rumble_lv"] = "6";
                        coreSettings["pokemini_screen_shake_lv"] = "0";
                        break;
                    case "rumble_high":
                        coreSettings["pokemini_rumble_lv"] = "10";
                        coreSettings["pokemini_screen_shake_lv"] = "0";
                        break;
                    default:
                        coreSettings["pokemini_rumble_lv"] = "10";
                        coreSettings["pokemini_screen_shake_lv"] = "3";
                        break;
                }
            }
        }

        private void ConfigurePom2(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "pom2")
                return;

            // System. Feature values are prefixed 'pom2lr_' : the standalone uses other values under 'pom2_' names
            BindFeature(coreSettings, "pom2_machine", "pom2lr_machine", "auto");
            BindFeature(coreSettings, "pom2_video_standard", "pom2lr_video_standard", "auto");
            BindFeature(coreSettings, "pom2_ramworks", "pom2lr_ramworks", "64k");

            // Disks
            BindBoolFeatureOn(coreSettings, "pom2_fast_disk_loading", "pom2lr_diskturbo", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "pom2_drive2", "pom2lr_drive2", "next", "empty");
            BindFeature(coreSettings, "pom2_disk_control_drive", "pom2lr_disk_control_drive", "1");

            // Shared 'disk_write' option. The core option asks for write PROTECTION : with protection off
            // the core runs the game from its own private copy, the romset is never modified
            string diskWrite = GetDiskWriteMode();
            coreSettings["pom2_write_protect"] = (diskWrite == "1" || diskWrite == "reset") ? "disabled" : "enabled";
            ResetPom2DiskCopies(system, SystemConfig["rom"]);

            // Expansion cards
            BindFeature(coreSettings, "pom2_mockingboard", "pom2lr_mockingboard", "ac");
            BindBoolFeature(coreSettings, "pom2_mouse", "pom2lr_mouse", "enabled", "disabled");

            // Video
            BindFeature(coreSettings, "pom2_display", "pom2lr_display", "auto");

            // Audio. The drive samples are read from 'bios\pom2\floppy_samples'
            BindBoolFeature(coreSettings, "pom2_drive_sounds", "pom2lr_drive_sounds", "enabled", "disabled");

            // Input
            BindFeature(coreSettings, "pom2_paddle_deadzone", "pom2lr_deadzone", "12.5%");
            BindBoolFeatureOn(coreSettings, "pom2_pad_profile", "pom2lr_pad_profile", "auto", "disabled");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "pom2lr_controller1", "1");

            // Netplay only sends the keyboard and the mouse of the ports set to them (port 3 keyboard, US layout, port 4 mouse).
            // Played alone, the typed characters follow the user's own layout and the mouse is read with port 1
            bool netplay = !string.IsNullOrEmpty(SystemConfig["netplaymode"]);
            retroarchConfig["input_libretro_device_p3"] = netplay ? "3" : "0";
            retroarchConfig["input_libretro_device_p4"] = netplay ? "2" : "0";
            if (netplay)
                retroarchConfig["input_player4_mouse_index"] = "0";
        }

        /// <summary>
        /// 'YES AND RESET THE DISK' for the POM2 core. Its private copies of a game are in 'saves\system\pom2\disks\game',
        /// game being the content's file name without extension (the .m3u, the disk or the zip) made portable by POM2
        /// (libretro/disk_storage.cpp, portable_name.cpp) : the folder is kept as '.bak'.
        /// </summary>
        private void ResetPom2DiskCopies(string system, string rom)
        {
            if (GetDiskWriteMode() != "reset" || string.IsNullOrEmpty(rom))
                return;

            string disksPath = Path.Combine(AppConfig.GetFullPath("saves"), system, "pom2", "disks");
            if (!Directory.Exists(disksPath))
                return;

            string game = Path.GetFileNameWithoutExtension(rom);

            // A name POM2 had to change (accents, other characters, length) ends with ' [first 8 chars of its SHA-256]'
            var folders = new List<string>();
            if (IsPom2PortableName(game))
                folders.Add(Path.Combine(disksPath, game));
            else
                folders.AddRange(Directory.GetDirectories(disksPath, "* [" + Pom2Sha256(game.Normalize(NormalizationForm.FormC)).Substring(0, 8) + "]"));

            foreach (string folder in folders.Where(f => Directory.Exists(f)))
            {
                try
                {
                    string backup = folder + ".bak";
                    if (Directory.Exists(backup))
                        Directory.Delete(backup, true);

                    Directory.Move(folder, backup);
                    SimpleLogger.Instance.Info("[Generator] Disk reset : POM2 copies of " + game + " kept as " + Path.GetFileName(backup));
                }
                catch (Exception ex) { SimpleLogger.Instance.Warning("[Generator] POM2 disk reset failed : " + ex.Message); }
            }
        }

        private static readonly string[] _windowsDeviceNames = new string[] { "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };

        /// <summary>A name POM2 keeps as it is : printable ASCII, none of &lt;&gt;:"/\|?*, no trailing dot or space, 64 chars at most, no device name.</summary>
        private static bool IsPom2PortableName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 64 || name.EndsWith(".") || name.EndsWith(" "))
                return false;

            if (name.Any(c => c < 0x20 || c >= 0x7f || "<>:\"/\\|?*".IndexOf(c) >= 0))
                return false;

            string device = name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            return !_windowsDeviceNames.Contains(device);
        }

        private static string Pom2Sha256(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
        }

        private void ConfigurePotator(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "potator")
                return;

            BindFeatureSlider(coreSettings, "potator_lcd_ghosting", "potator_ghosting", "0");
            BindFeature(coreSettings, "potator_palette", "potator_palette", "default");
        }

        private void ConfigurePpsspp(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "ppsspp")
                return;

            coreSettings["ppsspp_auto_frameskip"] = "disabled";
            if (SystemConfig.isOptSet("ppsspp_frameskip") && !string.IsNullOrEmpty(SystemConfig["ppsspp_frameskip"]) && SystemConfig["ppsspp_frameskip"].ToIntegerString() != "0")
                coreSettings["ppsspp_frameskip"] = SystemConfig["ppsspp_frameskip"].ToIntegerString();
            else
                coreSettings["ppsspp_frameskip"] = "disabled";

            if (SystemConfig.isOptSet("ppsspp_frameskiptype") && !string.IsNullOrEmpty(SystemConfig["ppsspp_frameskiptype"]))
            {
                if (SystemConfig["ppsspp_frameskiptype"] == "auto")
                {
                    coreSettings["ppsspp_frameskip"] = "1";
                    coreSettings["ppsspp_frameskiptype"] = "Number of frames";
                    coreSettings["ppsspp_auto_frameskip"] = "enabled";
                }
                else
                    coreSettings["ppsspp_frameskiptype"] = SystemConfig["ppsspp_frameskiptype"];
            }
            else
                coreSettings["ppsspp_frameskiptype"] = "Number of frames";

            coreSettings["ppsspp_locked_cpu_speed"] = "disabled";

            if ((Features.IsSupported("cheevos") && SystemConfig.getOptBoolean("retroachievements") && SystemConfig.getOptBoolean("retroachievements.hardcore")) || !SystemConfig.getOptBoolean("ppsspp_cheats"))
                coreSettings["ppsspp_cheats"] = "disabled";
            else
                coreSettings["ppsspp_cheats"] = "enabled";

            switch (SystemConfig["PerformanceMode"])
            {
                case "Fast":
                    coreSettings["ppsspp_spline_quality"] = "Low";
                    coreSettings["ppsspp_software_skinning"] = "enabled";
                    coreSettings["ppsspp_gpu_hardware_transform"] = "enabled";
                    coreSettings["ppsspp_fast_memory"] = "enabled";
                    coreSettings["ppsspp_lazy_texture_caching"] = "enabled";
                    coreSettings["ppsspp_force_lag_sync"] = "disabled";
                    break;
                case "Balanced":
                    coreSettings["ppsspp_spline_quality"] = "Medium";
                    coreSettings["ppsspp_software_skinning"] = "disabled";
                    coreSettings["ppsspp_gpu_hardware_transform"] = "enabled";
                    coreSettings["ppsspp_fast_memory"] = "enabled";
                    coreSettings["ppsspp_lazy_texture_caching"] = "disabled";
                    coreSettings["ppsspp_force_lag_sync"] = "disabled";
                    break;
                case "Accurate":
                    coreSettings["ppsspp_spline_quality"] = "High";
                    coreSettings["ppsspp_software_skinning"] = "disabled";
                    coreSettings["ppsspp_gpu_hardware_transform"] = "disabled";
                    coreSettings["ppsspp_fast_memory"] = "disabled";
                    coreSettings["ppsspp_lazy_texture_caching"] = "disabled";
                    coreSettings["ppsspp_force_lag_sync"] = "enabled";
                    break;
                default:
                    coreSettings["ppsspp_spline_quality"] = "High";
                    coreSettings["ppsspp_software_skinning"] = "enabled";
                    coreSettings["ppsspp_gpu_hardware_transform"] = "enabled";
                    coreSettings["ppsspp_fast_memory"] = "enabled";
                    coreSettings["ppsspp_lazy_texture_caching"] = "disabled";
                    coreSettings["ppsspp_force_lag_sync"] = "disabled";
                    break;
            }

            BindFeature(coreSettings, "ppsspp_cpu_core", "ppsspp_cpu_core", "JIT");
            BindFeature(coreSettings, "ppsspp_inflight_frames", "ppsspp_inflight_frames", "Up to 1");
            BindFeature(coreSettings, "ppsspp_internal_resolution", "ppsspp_internal_resolution", "480x272");
            BindFeature(coreSettings, "ppsspp_texture_anisotropic_filtering", "ppsspp_texture_anisotropic_filtering", "disabled");
            BindFeature(coreSettings, "ppsspp_texture_filtering", "ppsspp_texture_filtering", "Auto");
            BindFeature(coreSettings, "ppsspp_texture_scaling_type", "ppsspp_texture_scaling_type", "xbrz");

            if (SystemConfig.isOptSet("ppsspp_texture_scaling_level") && !string.IsNullOrEmpty(SystemConfig["ppsspp_texture_scaling_level"]))
            {
                string scale = SystemConfig["ppsspp_texture_scaling_level"].ToIntegerString() + "x";
                
                if (scale == "1x")
                    coreSettings["ppsspp_texture_scaling_level"] = "disabled";
                else
                    coreSettings["ppsspp_texture_scaling_level"] = scale;
            }
            else
                coreSettings["ppsspp_texture_scaling_level"] = "disabled";

            BindBoolFeature(coreSettings, "ppsspp_texture_deposterize", "ppsspp_texture_deposterize", "enabled", "disabled");
            BindFeature(coreSettings, "ppsspp_language", "ppsspp_language", "Automatic");
            BindFeature(coreSettings, "ppsspp_io_timing_method", "ppsspp_io_timing_method", "Fast");
            BindBoolFeature(coreSettings, "ppsspp_ignore_bad_memory_access", "ppsspp_ignore_bad_memory_access", "enabled", "disabled");
            BindBoolFeature(coreSettings, "ppsspp_texture_replacement", "ppsspp_texture_replacement", "enabled", "disabled");
            BindFeature(coreSettings, "ppsspp_button_preference", "ppsspp_button_preference", "Cross");
        }

        private void ConfigurePrBoom(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "prboom")
                return;

            
            BindFeature(coreSettings, "prboom-resolution", "prboom_resolution", "320x200");
            BindFeature(coreSettings, "prboom-color_format", "prboom_color_format", "16bits");
            BindFeature(coreSettings, "prboom-render_threads", "prboom_render_threads", "OFF");
            BindFeature(coreSettings, "prboom-complevel", "prboom_complevel", "-1");
            BindBoolFeatureOn(coreSettings, "prboom-find_recursive_on", "prboom_recursive", "enabled", "disabled");
            BindBoolFeature(coreSettings, "prboom-wall_decals", "prboom_wall_decals", "enabled", "disabled");

            BindBoolFeature(coreSettings, "prboom-mouse_on", "prboom_mouse", "enabled", "disabled");
            BindFeatureSlider(coreSettings, "prboom-analog_deadzone", "prboom_analog_deadzone", "15");
            BindBoolFeature(coreSettings, "prboom-rumble", "prboom_rumble", "enabled", "disabled");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "DoomControllerP1", "1");
        }

        private void ConfigureProSystem(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "prosystem")
                return;

            BindFeature(coreSettings, "prosystem_color_depth", "prosystem_color_depth", "16bit");

            // Audio Filter
            if (Features.IsSupported("prosystem_low_pass_filter"))
            {
                if (SystemConfig.isOptSet("prosystem_low_pass_filter") && SystemConfig["prosystem_low_pass_filter"].ToIntegerString() != "0")
                {
                    coreSettings["prosystem_low_pass_filter"] = "enabled";
                    coreSettings["prosystem_low_pass_range"] = SystemConfig["prosystem_low_pass_filter"].ToIntegerString();
                }
                else
                {
                    coreSettings["prosystem_low_pass_filter"] = "disabled";
                    coreSettings["prosystem_low_pass_range"] = "60";
                }
            }

            BindBoolFeature(coreSettings, "prosystem_gamepad_dual_stick_hack", "dual_stick_hack", "enabled", "disabled");
        }

        private void ConfigurePuae(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "puae")
                return;

            coreSettings["puae_video_options_display"] = "enabled";
            coreSettings["puae_audio_options_display"] = "enabled";
            coreSettings["puae_use_whdload"] = "enabled";

            // System options
            BindFeature(coreSettings, "puae_model", "model", "auto");

            // "auto" picks the machine by media type (floppy, hard drive, CD) unless the path contains a tag.
            // Shared core options file: always written, user choice or per-system default
            switch (system)
            {
                case "amiga1200":
                    BindFeature(coreSettings, "puae_model_fd", "puae_model_fd", "A1200OG", true);
                    BindFeature(coreSettings, "puae_model_hd", "puae_model_hd", "A1200", true);
                    break;
                case "amiga4000":
                    BindFeature(coreSettings, "puae_model_fd", "puae_model_fd", "A4040", true);
                    BindFeature(coreSettings, "puae_model_hd", "puae_model_hd", "A4040", true);
                    break;
                default:
                    BindFeature(coreSettings, "puae_model_fd", "puae_model_fd", "A500", true);
                    BindFeature(coreSettings, "puae_model_hd", "puae_model_hd", "A1200", true);
                    break;
            }

            // CDs boot as CD32 unless told otherwise
            coreSettings["puae_model_cd"] = system == "amigacdtv" ? "CDTV" : "CD32";

            BindFeature(coreSettings, "puae_cpu_compatibility", "cpu_compatibility", "exact");
            BindFeature(coreSettings, "puae_cpu_multiplier", "cpu_multiplier", "0");
            BindFeature(coreSettings, "puae_kickstart", "puae_kickstart", "auto");
            BindFeature(coreSettings, "puae_use_whdload_prefs", "whdload", "config");
            BindFeature(coreSettings, "puae_floppy_speed", "floppy_speed", "100");
            
            if (SystemConfig.isOptSet("floppy_sound") && !string.IsNullOrEmpty(SystemConfig["floppy_sound"]))
            {
                int floppy_sound = SystemConfig["floppy_sound"].ToIntegerString().ToInteger();
                int volume = 100 - floppy_sound;
                coreSettings["puae_floppy_sound"] = volume.ToString();
            }
            else
                coreSettings["puae_floppy_sound"] = "75";

            BindFeature(coreSettings, "puae_cd_speed", "puae_cd_speed", "100");
            BindBoolFeature(coreSettings, "puae_cd_startup_delayed_insert", "puae_cd_delay", "enabled", "disabled");

            // Video options
            BindFeature(coreSettings, "puae_video_resolution", "video_resolution", "auto");
            BindFeature(coreSettings, "puae_video_standard", "video_standard", "PAL auto");
            BindFeature(coreSettings, "puae_crop", "puae_crop", "auto");
            BindFeature(coreSettings, "puae_crop_mode", "puae_crop_mode", "both");
            BindFeature(coreSettings, "puae_gfx_colors", "puae_gfx_colors", "16bit");

            // Control options
            if (system == "amigacd32")
                BindFeature(coreSettings, "puae_cd32pad_options", "pad32_options", "disabled");
            else
                BindFeature(coreSettings, "puae_retropad_options", "pad_options", "disabled");

            BindFeature(retroarchConfig, "input_libretro_device_p1", "puae_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "puae_controller2", "1");
            BindFeature(coreSettings, "puae_analogmouse", "puae_analogmouse", "both");
            BindFeatureSlider(coreSettings, "puae_mouse_speed", "puae_mouse_speed", "100");
            BindFeatureSlider(coreSettings, "puae_analogmouse_deadzone", "puae_analogmouse_deadzone", "20");
            BindBoolFeature(coreSettings, "puae_physical_keyboard_pass_through", "puae_keyboard_pass_through", "enabled", "disabled");
            BindFeature(coreSettings, "puae_joyport_order", "puae_joyport_order", "1234");
            BindFeature(coreSettings, "puae_joyport", "puae_joyport", "joystick");
        }

        private void ConfigurePX68k(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "px68k")
                return;

            BindFeature(coreSettings, "px68k_cpuspeed", "px68k_cpuspeed", "10Mhz");
            BindFeature(coreSettings, "px68k_ramsize", "px68k_ramsize", "2MB");
            BindFeature(coreSettings, "px68k_frameskip", "px68k_frameskip", "Full Frame");
            BindFeature(coreSettings, "px68k_joytype1", "px68k_joytype", "Default (2 Buttons)");
            BindFeature(coreSettings, "px68k_joytype2", "px68k_joytype", "Default (2 Buttons)");
            BindFeature(coreSettings, "px68k_joy1_select", "px68k_joy1_select", "Default");
            BindFeature(coreSettings, "px68k_joy_mouse", "px68k_joy_mouse", "Mouse");

            // Write config.ini file
            string iniFile = Path.Combine(AppConfig.GetFullPath("bios"), "keropi", "config");

            try
            {
                using (var ini = new IniFile(iniFile, IniOptions.KeepEmptyValues))
                {
                    // Cleaning
                    ini.WriteValue("WinX68k", "StartDir", null);
                    ini.WriteValue("WinX68k", "FDD0", null);
                    ini.WriteValue("WinX68k", "FDD1", null);
                    
                    for (int i = 0; i < 16; i++)
                        ini.WriteValue("WinX68k", "HDD" + i, null);

                    // Writing values
                    if (SystemConfig["rom"] != null)
                    {
                        string rom = SystemConfig["rom"];
                        string romPath = Path.GetDirectoryName(SystemConfig["rom"]);
                        string ext = Path.GetExtension(rom).ToLowerInvariant();
                        ini.WriteValue("WinX68k", "StartDir", romPath);

                        if (ext == ".hdf")
                        {
                            ini.WriteValue("WinX68k", "HDD0", rom);
                            ini.WriteValue("WinX68k", "FDD0", null);
                            ini.WriteValue("WinX68k", "FDD1", null);

                        }
                        else if (ext == ".dim")
                        {
                            ini.WriteValue("WinX68k", "FDD0", rom);
                            for (int i = 0; i < 16; i++)
                            {
                                ini.WriteValue("WinX68k", "HDD" + i, null);
                            }
                        }
                        else if (ext == ".m3u")
                        {
                            var lines = File.ReadAllLines(rom);
                            if (lines.Length > 1 && lines[0].EndsWith(".dim"))
                            {
                                ini.WriteValue("WinX68k", "FDD0", Path.Combine(romPath, lines[0]));
                                ini.WriteValue("WinX68k", "FDD1", Path.Combine(romPath, lines[1]));
                                for (int i = 0; i < 16; i++)
                                {
                                    ini.WriteValue("WinX68k", "HDD" + i, null);
                                }
                            }
                            else if (lines.Length > 0 && lines[0].EndsWith(".dim"))
                            {
                                ini.WriteValue("WinX68k", "FDD0", Path.Combine(romPath, lines[0]));
                                for (int i = 0; i < 16; i++)
                                {
                                    ini.WriteValue("WinX68k", "HDD" + i, null);
                                }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private void ConfigureQuasi88(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "quasi88")
                return;

            BindFeature(coreSettings, "q88_basic_mode", "q88_basic_mode", "N88 V2");
            BindFeature(coreSettings, "q88_cpu_clock", "q88_cpu_clock", "4");
            BindBoolFeature(coreSettings, "q88_pcg-8100", "q88_pcg-8100", "enabled", "disabled");
            BindFeature(coreSettings, "q88_sound_board", "q88_sound_board", "OPNA");

            // Controller type
            BindFeature(retroarchConfig, "input_libretro_device_p1", "pc88_controller1", "1");
        }

        private void ConfigureRace(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "race")
                return;

            BindFeature(coreSettings, "race_language", "race_language", "english");
        }

        private void ConfigureRetro8(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "retro8")
                return;

            string rom = SystemConfig["rom"];
            if (Path.GetExtension(rom).ToLowerInvariant() == ".png")
                retroarchConfig["builtin_imageviewer_enable"] = "false";
        }

        private void ConfigureSameBoy(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "sameboy")
                return;

            BindFeature(coreSettings, "sameboy_rtc", "sameboy_rtc", "sync to system clock");

            if (system == "gb")
                coreSettings["sameboy_model"] = "Game Boy";
            else if (system == "gbc")
                coreSettings["sameboy_model"] = "Game Boy Color";
            else if (system == "gb2players")
                coreSettings["sameboy_model"] = "Game Boy";
            else if (system == "gbc2players")
                coreSettings["sameboy_model"] = "Game Boy Color";
            else if (system == "sgb")
                coreSettings["sameboy_model"] = "Super Game Boy";

            if (SystemConfig.isOptSet("sameboy_model") && !string.IsNullOrEmpty(SystemConfig["sameboy_model"]))
                coreSettings["sameboy_model"] = SystemConfig["sameboy_model"];

            bool multiplayer = (system == "gb2players" || system == "gbc2players");

            if (multiplayer)
            {
                coreSettings["sameboy_link"] = "enabled";
                coreSettings["sameboy_dual"] = "enabled";
                coreSettings["sameboy_rtc"] = "sync to system clock";
                BindFeature(coreSettings, "sameboy_screen_layout", "sameboy_screen_layout", "left-right");
                BindFeature(coreSettings, "sameboy_audio_output", "sameboy_audio_output", "Game Boy #1");

                if (system == "gb2players")
                {
                    BindFeature(coreSettings, "sameboy_mono_palette", "sameboy_mono_palette", "greyscale");
                    BindFeature(coreSettings, "sameboy_mono_palette_1", "sameboy_mono_palette", "greyscale");
                    BindFeature(coreSettings, "sameboy_mono_palette_2", "sameboy_mono_palette", "greyscale");
                }

                else if (system == "gbc2players")
                {
                    BindFeature(coreSettings, "sameboy_color_correction_mode", "sameboy_color_correction_mode", "emulate hardware");
                    BindFeature(coreSettings, "sameboy_color_correction_mode_1", "sameboy_color_correction_mode", "emulate hardware");
                    BindFeature(coreSettings, "sameboy_color_correction_mode_2", "sameboy_color_correction_mode", "emulate hardware");
                }
            }

            else
            {
                coreSettings["sameboy_link"] = "disabled";
                coreSettings["sameboy_dual"] = "disabled";

                if (system == "gb")
                {
                    BindFeature(coreSettings, "sameboy_mono_palette", "sameboy_mono_palette", "greyscale");
                }

                else if (system == "gbc")
                {
                    BindFeature(coreSettings, "sameboy_color_correction_mode", "sameboy_color_correction_mode", "emulate hardware");
                }
            }
        }

        private void ConfigureSameCDI(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "same_cdi")
                return;

            BindFeature(coreSettings, "same_cdi_altres", "samecdi_resolution", "640x480");
            BindBoolFeature(coreSettings, "same_cdi_throttle", "same_cdi_throttle", "enabled", "disabled");

            // The core only reads bios\same_cdi\bios: copy the MAME set of the bios folder when missing
            string biosPath = AppConfig.GetFullPath("bios");
            if (string.IsNullOrEmpty(biosPath))
                return;

            string sameCdiBios = Path.Combine(biosPath, "same_cdi", "bios", "cdimono1.zip");
            string mameBios = Path.Combine(biosPath, "cdimono1.zip");

            if (!File.Exists(sameCdiBios) && File.Exists(mameBios))
            {
                try
                {
                    FileTools.TryCreateDirectory(Path.GetDirectoryName(sameCdiBios));
                    File.Copy(mameBios, sameCdiBios);
                }
                catch (Exception ex) { SimpleLogger.Instance.Error("[SAME_CDI] Failed to copy " + mameBios + ": " + ex.Message); }
            }
        }

        private void ConfigureSameDuck(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "sameduck")
                return;

            BindBoolFeature(coreSettings, "sameduck_rumble", "sameduck_rumble", "never", "all games");
        }

        private void ConfigureScummVM(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "scummvm")
                return;

            BindFeature(coreSettings, "scummvm_analog_response", "scummvm_analog_response", "linear");
            BindFeature(coreSettings, "scummvm_analog_deadzone", "scummvm_analog_deadzone", "15");
            BindFeature(coreSettings, "scummvm_gamepad_cursor_speed", "scummvm_gamepad_cursor_speed", "1.0");
            BindFeature(coreSettings, "scummvm_pointer_device", "scummvm_pointer_device", "mouse");

            try
            {
                // Use scummvm.ini for options not available in retroarch-core-options.cfg
                // The core reads it from the system folder: create it if missing so that options apply from the first launch
                string biosPath = AppConfig.GetFullPath("bios");
                string iniPath = Path.Combine(biosPath, "scummvm.ini");

                using (var ini = new IniFile(iniPath))
                {
                    ini.WriteValue("scummvm", "extrapath", Path.Combine(biosPath, "scummvm", "extra"));
                    ini.WriteValue("scummvm", "themepath", Path.Combine(biosPath, "scummvm", "theme"));

                    // The core falls back to the system folder when the save folder does not exist
                    string savePath = Path.Combine(AppConfig.GetFullPath("saves"), "scummvm");
                    if (!Directory.Exists(savePath)) try { Directory.CreateDirectory(savePath); }
                        catch { }

                    ini.WriteValue("scummvm", "savepath", savePath);

                    // Music driver, AdLib/MIDI mixing and soundfont (shared with the standalone emulator)
                    ScummVmGenerator.SetupAudio(ini, biosPath);

                    // Text and Speech (enable subtitles, speech or both)
                    if (SystemConfig["TextSpeech"] == "Speech")
                    {
                        ini.WriteValue("scummvm", "speech_mute", "false");
                        ini.WriteValue("scummvm", "subtitles", "false");
                    }
                    else if (SystemConfig["TextSpeech"] == "Subtitles")
                    {
                        ini.WriteValue("scummvm", "speech_mute", "true");
                        ini.WriteValue("scummvm", "subtitles", "true");
                    }
                    else
                    {
                        ini.WriteValue("scummvm", "speech_mute", "false");
                        ini.WriteValue("scummvm", "subtitles", "true");
                    }
                }
            }
            catch { }
        }

        private void ConfigureSm2(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "sm2")
                return;

            // Mandatory game database, it must match the core version: shipped with the core (cores\sm2-emu\games.xml) and copied to bios\sm2-emu
            string biosDb = Path.Combine(AppConfig.GetFullPath("bios"), "sm2-emu", "games.xml");
            if (!File.Exists(biosDb))
                SimpleLogger.Instance.Error("[LibretroGenerator] sm2: missing " + biosDb);

            // Video: the Auto renderer follows the RetroArch video driver (glcore by default, see defaultVideoDriver)
            BindFeature(coreSettings, "sm2_renderer", "sm2_renderer", "auto");
            BindFeature(coreSettings, "sm2_internal_resolution", "sm2_internal_resolution", "1");
            BindFeature(coreSettings, "sm2_texture_filter", "sm2_texture_filter", "faithful");
            BindFeature(coreSettings, "sm2_upscale_2d", "sm2_upscale_2d", "faithful");
            BindBoolFeature(coreSettings, "sm2_widescreen_mode", "sm2_widescreen_mode", "expand_3d", "stretch");
            BindBoolFeature(coreSettings, "sm2_av_timing", "sm2_av_timing", "native", "60hz");

            // Widescreen expansion is suppressed unless the core aspect ratio is Auto or 16:9
            if (SystemConfig.getOptBoolean("sm2_widescreen_mode"))
                coreSettings["sm2_aspect_ratio"] = "auto";

            // System
            BindBoolFeatureOn(coreSettings, "sm2_rom_crc_verification", "sm2_rom_crc_verification", "enabled", "disabled");

            // Controls
            coreSettings["sm2_controller_profile_type"] = ArcadeTestService("sm2_test_service") ? "test_service" : "normal";
            BindBoolFeatureOn(coreSettings, "sm2_gamepad_rumble", "sm2_gamepad_rumble", "enabled", "disabled");
            BindFeature(coreSettings, "sm2_four_speed_shifter", "sm2_four_speed_shifter", "h_gate");
            BindFeature(coreSettings, "sm2_gun_stick_control", "sm2_gun_stick_control", "relative");

            // Guns: with real lightguns, only read the lightgun so a gamepad stick or the mouse cannot move the aim
            coreSettings["sm2_gun_input"] = SystemConfig.getOptBoolean("use_guns") ? "lightgun" : "hybrid";
            BindFeature(coreSettings, "sm2_crosshairs", "sm2_crosshairs", "auto");
            BindFeature(coreSettings, "sm2_crosshair_timeout", "sm2_crosshair_timeout", "disabled");
            BindBoolFeature(coreSettings, "sm2_hide_shot_flash", "sm2_hide_shot_flash", "enabled", "disabled");

            // Wheel, handlebar, board... on the left stick: the stick must not also press the D-pad (views, selections)
            if (!SystemConfig.isOptSet("analogToDpad") && Sm2UsesLeftStick(biosDb, Path.GetFileNameWithoutExtension(SystemConfig["rom"])))
            {
                retroarchConfig["input_player1_analog_dpad_mode"] = "0";
                retroarchConfig["input_player2_analog_dpad_mode"] = "0";
            }

            SetupLightGuns(retroarchConfig, "1", core);
        }

        // True if the game (or its parent) has an analog control in the SM2 database, except the baseball bat (right stick)
        private static bool Sm2UsesLeftStick(string gamesXml, string romName)
        {
            if (!File.Exists(gamesXml) || string.IsNullOrEmpty(romName))
                return false;

            string xml = Regex.Replace(File.ReadAllText(gamesXml), "<!--.*?-->", "", RegexOptions.Singleline);

            for (string name = romName; !string.IsNullOrEmpty(name);)
            {
                var game = Regex.Match(xml, "<game\\s+name=\"" + Regex.Escape(name) + "\"(?<attrs>[^>]*)>(?<body>.*?)</game>", RegexOptions.Singleline);
                if (!game.Success)
                    return false;

                // A clone without analog channels uses the controls of its parent
                var controls = Regex.Matches(game.Groups["body"].Value, "control=\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).Where(c => c != "none").ToList();
                if (controls.Count > 0)
                    return controls.Any(c => c != "bat1" && c != "bat2");

                var parent = Regex.Match(game.Groups["attrs"].Value, "parent=\"([^\"]+)\"");
                name = parent.Success ? parent.Groups[1].Value : null;
            }

            return false;
        }

        private void ConfigureSNes9x(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "snes9x" && core != "snes9x_next")
                return;

            coreSettings["snes9x_show_advanced_av_settings"] = "enabled";

            BindFeature(coreSettings, "snes9x_blargg", "snes9x_blargg", "disabled");
            BindFeature(coreSettings, "snes9x_overscan", "snes9x_overscan", "auto");
            BindFeature(coreSettings, "snes9x_region", "snes9x_region", "auto");
            BindFeature(coreSettings, "snes9x_hires_blend", "snes9x_hires_blend", "disabled");
            BindFeature(coreSettings, "snes9x_audio_interpolation", "snes9x_audio_interpolation", "gaussian");
            BindFeature(coreSettings, "snes9x_overclock_superfx", "snes9x_overclock_superfx", "100%");


            BindFeature(coreSettings, "snes9x_overclock_cycles", "snes9x_overclock_cycles", "disabled");
            BindBoolFeature(coreSettings, "snes9x_echo_buffer_hack", "snes9x_echo_buffer_hack", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "snes9x_block_invalid_vram_access", "snes9x_block_invalid_vram_access", "enabled", "disabled");

            // Unsafe hacks override the two options above
            if (SystemConfig.getOptBoolean("Snes9x_UnsafeHacks"))
            {
                coreSettings["snes9x_echo_buffer_hack"] = "enabled";
                coreSettings["snes9x_randomize_memory"] = "enabled";
                coreSettings["snes9x_reduce_sprite_flicker"] = "enabled";
                coreSettings["snes9x_block_invalid_vram_access"] = "disabled";
            }
            else
            {
                coreSettings["snes9x_randomize_memory"] = "disabled";
                coreSettings["snes9x_reduce_sprite_flicker"] = "disabled";
            }

            // Advanced video options (config must be done in Core options menu)
            if (SystemConfig.isOptSet("SnesAdvancedVideoOptions") && SystemConfig["SnesAdvancedVideoOptions"] == "config")
            {
                coreSettings["snes9x_layer_1"] = "disabled";
                coreSettings["snes9x_layer_2"] = "disabled";
                coreSettings["snes9x_layer_3"] = "disabled";
                coreSettings["snes9x_layer_4"] = "disabled";
                coreSettings["snes9x_layer_5"] = "disabled";
                coreSettings["snes9x_gfx_clip"] = "disabled";
                coreSettings["snes9x_gfx_transp"] = "disabled";
            }
            else
            {
                coreSettings["snes9x_layer_1"] = "enabled";
                coreSettings["snes9x_layer_2"] = "enabled";
                coreSettings["snes9x_layer_3"] = "enabled";
                coreSettings["snes9x_layer_4"] = "enabled";
                coreSettings["snes9x_layer_5"] = "enabled";
                coreSettings["snes9x_gfx_clip"] = "enabled";
                coreSettings["snes9x_gfx_transp"] = "enabled";
            }

            // Advanced audio options (config must be done in Core options menu)
            if (SystemConfig.isOptSet("SnesAdvancedAudioOptions") && SystemConfig["SnesAdvancedAudioOptions"] == "config")
            {
                coreSettings["snes9x_sndchan_volume_1"] = "0";
                coreSettings["snes9x_sndchan_volume_2"] = "0";
                coreSettings["snes9x_sndchan_volume_3"] = "0";
                coreSettings["snes9x_sndchan_volume_4"] = "0";
                coreSettings["snes9x_sndchan_volume_5"] = "0";
                coreSettings["snes9x_sndchan_volume_6"] = "0";
                coreSettings["snes9x_sndchan_volume_7"] = "0";
                coreSettings["snes9x_sndchan_volume_8"] = "0";
            }
            else
            {
                coreSettings["snes9x_sndchan_volume_1"] = "100";
                coreSettings["snes9x_sndchan_volume_2"] = "100";
                coreSettings["snes9x_sndchan_volume_3"] = "100";
                coreSettings["snes9x_sndchan_volume_4"] = "100";
                coreSettings["snes9x_sndchan_volume_5"] = "100";
                coreSettings["snes9x_sndchan_volume_6"] = "100";
                coreSettings["snes9x_sndchan_volume_7"] = "100";
                coreSettings["snes9x_sndchan_volume_8"] = "100";
            }

            BindFeature(retroarchConfig, "input_libretro_device_p1", "SnesControllerP1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "SnesControllerP2", "1");
            if (SystemConfig["SnesControllerP2"] == "2")
                retroarchConfig["input_player2_mouse_index"] = "0";

            if (Controllers.Count > 2)
            {
                retroarchConfig["input_libretro_device_p2"] = "257";
                retroarchConfig["input_libretro_device_p3"] = "1";
                retroarchConfig["input_libretro_device_p4"] = "1";
                retroarchConfig["input_libretro_device_p5"] = "1";
            }

            coreSettings["snes9x_show_lightgun_settings"] = "enabled";
            BindFeature(coreSettings, "snes9x_lightgun_mode", "snes9x_lightgun_mode", "Lightgun"); // Lightgun mode

            if (SystemConfig.getOptBoolean("use_guns"))
            {
                string gunId = "260";

                var gunInfo = Program.GunGames.FindGunGame(system, SystemConfig["rom"]);
                if (gunInfo != null && gunInfo.GunType == "justifier")
                    gunId = "516";

                coreSettings["snes9x_superscope_reverse_buttons"] = (gunInfo != null && gunInfo.ReversedButtons ? "enabled" : "disabled");

                SetupLightGuns(retroarchConfig, gunId, core, 2);
            }
        }

        private void ConfigureSNes9x2005(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "snes9x2005")
                return;

            BindFeature(coreSettings, "snes9x_2005_region", "snes9x_2005_region", "auto");
            BindBoolFeature(coreSettings, "snes9x_2005_reduce_sprite_flicker", "snes9x_2005_reduce_sprite_flicker", "enabled", "disabled");
            BindBoolFeature(coreSettings, "snes9x_2005_frameskip", "snes9x_2005_frameskip", "auto", "disabled");
        }

        private void ConfigureStella(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "stella")
                return;

            BindFeature(coreSettings, "stella_console", "stella_console", "auto");
            BindFeature(coreSettings, "stella_palette", "stella_palette", "standard");
            BindFeature(coreSettings, "stella_filter", "stella_filter", "disabled");
            BindBoolFeature(coreSettings, "stella_crop_hoverscan", "stella_crop_hoverscan", "enabled", "disabled");
            BindBoolFeatureAuto(coreSettings, "stella_phosphor", "stella_phosphor", "on", "off", "auto");

            // Lightgun
            BindBoolFeature(coreSettings, "stella_lightgun_crosshair", "stella_lightgun_crosshair", "enabled", "disabled");
            SetupLightGuns(retroarchConfig, "4", core);
        }

        private void ConfigureStella2014(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "stella2014")
                return;

            BindFeature(coreSettings, "stella2014_color_depth", "stella2014_color_depth", "16bit");
            BindFeature(coreSettings, "stella2014_mix_frames", "stella2014_mix_frames", "disabled");

            // Audio Filter
            if (Features.IsSupported("stella2014_low_pass_filter"))
            {
                if (SystemConfig.isOptSet("stella2014_low_pass_filter") && SystemConfig["stella2014_low_pass_filter"].ToIntegerString() != "0")
                {
                    coreSettings["stella2014_low_pass_filter"] = "enabled";
                    coreSettings["stella2014_low_pass_range"] = SystemConfig["stella2014_low_pass_filter"].ToIntegerString();
                }
                else
                {
                    coreSettings["stella2014_low_pass_filter"] = "disabled";
                    coreSettings["stella2014_low_pass_range"] = "60";
                }
            }
        }

        private void ConfigureSupermodel(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "supermodel")
                return;

            // Game database read by the core: bios\supermodel\Games.xml (Config\Games.xml still read)
            if (GetSupermodelGamesXml() == null)
                SimpleLogger.Instance.Error("[LibretroGenerator] supermodel: missing " + Path.Combine(AppConfig.GetFullPath("bios"), "supermodel", "Games.xml"));

            // Video
            BindFeature(coreSettings, "supermodel_resolution", "supermodel_resolution", "native");
            BindBoolFeatureOn(coreSettings, "supermodel_renderer_3d", "supermodel_new3d", "new3d", "legacy3d");
            BindBoolFeature(coreSettings, "supermodel_quad_rendering", "supermodel_quad_rendering", "enabled", "disabled");
            BindBoolFeature(coreSettings, "supermodel_av_timing", "supermodel_av_timing", "native", "60hz");
            BindFeatureSlider(coreSettings, "supermodel_supersampling", "supermodel_supersampling", "1");
            BindFeature(coreSettings, "supermodel_upscale_mode", "supermodel_upscale_mode", "2");
            BindFeature(coreSettings, "supermodel_crt_colors", "supermodel_crt_colors", "0");
            BindBoolFeature(coreSettings, "supermodel_no_white_flash", "supermodel_no_white_flash", "enabled", "disabled");

            // Widescreen: 1 = 3D only, 2 = 3D + wide 2D background
            if (SystemConfig["supermodel_wide_screen"] == "2")
                coreSettings["supermodel_wide_screen"] = "wide_background";
            else if (SystemConfig["supermodel_wide_screen"] == "1")
                coreSettings["supermodel_wide_screen"] = "enabled";
            else
                coreSettings["supermodel_wide_screen"] = "disabled";

            // Legacy3D needs an OpenGL compatibility context (New3D runs on glcore, see defaultVideoDriver)
            if (coreSettings["supermodel_renderer_3d"] == "legacy3d")
            {
                retroarchConfig["video_driver"] = "gl";
                _coreVideoDriverForce = true;
            }

            // Emulation
            BindFeature(coreSettings, "supermodel_ppc_frequency", "supermodel_ppc_frequency", "auto");
            BindBoolFeature(coreSettings, "supermodel_emulation_threading", "supermodel_disable_multithreading", "single", "multi_gpu");
            BindBoolFeature(coreSettings, "supermodel_scsp_dsp", "supermodel_legacy_dsp", "legacy", "new");

            // Native 57.524 Hz timing needs a multi-threaded mode for continuous audio
            if (coreSettings["supermodel_av_timing"] == "native" && coreSettings["supermodel_emulation_threading"] == "single")
                coreSettings["supermodel_emulation_threading"] = "multi";

            // Controls: Test / Service on R3 / L3 with the base RetroPad, without them with the RetroPad subclass (257)
            string device = ArcadeTestService("supermodel_test_service") ? "1" : "257";
            retroarchConfig["input_libretro_device_p1"] = device;
            retroarchConfig["input_libretro_device_p2"] = device;

            BindBoolFeatureOn(coreSettings, "supermodel_force_feedback", "supermodel_force_feedback", "enabled", "disabled");
            BindFeature(coreSettings, "supermodel_four_speed_shifter", "supermodel_four_speed_shifter", "h_gate");

            // Driving games: the steering stick must not press the D-pad (VR / view buttons)
            var inputs = GetSupermodelGameInputs(Path.GetFileNameWithoutExtension(SystemConfig["rom"]));
            if (inputs != null && inputs.Contains("vehicle") && !SystemConfig.isOptSet("analogToDpad"))
            {
                retroarchConfig["input_player1_analog_dpad_mode"] = "0";
                retroarchConfig["input_player2_analog_dpad_mode"] = "0";
            }

            // Guns: with real lightguns, only read the lightgun so a gamepad stick or the mouse cannot move the aim
            coreSettings["supermodel_gun_input"] = SystemConfig.getOptBoolean("use_guns") ? "lightgun" : "hybrid";
            BindFeature(coreSettings, "supermodel_crosshairs", "supermodel_crosshairs", "0");

            SetupLightGuns(retroarchConfig, device, core);
        }

        // Games.xml of the Supermodel core, null if missing
        private static string GetSupermodelGamesXml()
        {
            string folder = Path.Combine(Program.AppConfig.GetFullPath("bios"), "supermodel");
            return new[] { Path.Combine(folder, "Games.xml"), Path.Combine(folder, "Config", "Games.xml") }.FirstOrDefault(File.Exists);
        }

        /// <summary>
        /// Input types of a game in the Games.xml of the Supermodel core (parent inputs for a clone without its own).
        /// Null if the file or the game is not found. Also used by the generated tattoo.
        /// </summary>
        public static HashSet<string> GetSupermodelGameInputs(string romName)
        {
            string file = GetSupermodelGamesXml();
            if (file == null || string.IsNullOrEmpty(romName))
                return null;

            string xml = File.ReadAllText(file);

            for (string name = romName; !string.IsNullOrEmpty(name);)
            {
                var game = Regex.Match(xml, "<game\\s+name=\"" + Regex.Escape(name) + "\"(?<attrs>[^>]*)>(?<body>.*?)</game>", RegexOptions.Singleline);
                if (!game.Success)
                    return null;

                var inputs = Regex.Matches(game.Groups["body"].Value, "<input\\s+type=\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
                if (inputs.Count > 0)
                    return new HashSet<string>(inputs);

                var parent = Regex.Match(game.Groups["attrs"].Value, "parent=\"([^\"]+)\"");
                name = parent.Success ? parent.Groups[1].Value : null;
            }

            return null;
        }

        private void ConfigureSwanStation(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "swanstation")
                return;

            BindFeature(coreSettings, "swanstation_Console_Region", "swanstation_region", "Auto");
            BindFeature(coreSettings, "swanstation_GPU_Renderer", "swanstation_GPU", "Auto");
            BindFeature(coreSettings, "swanstation_GPU_TextureFilter", "swanstation_texturefilter", "Nearest");
            BindFeature(coreSettings, "swanstation_Display_AspectRatio", "swanstation_aspectratio", "Native");
            BindFeature(coreSettings, "swanstation_Display_CropMode", "swanstation_cropmode", "Overscan");
            BindFeature(coreSettings, "swanstation_GPU_ResolutionScale", "internal_resolution", "1");
            BindBoolFeature(coreSettings, "swanstation_GPU_ForceNTSCTimings", "force_ntsc_timings", "true", "false");
            BindBoolFeature(coreSettings, "swanstation_GPU_WidescreenHack", "widescreen_hack", "true", "false");
            BindFeature(coreSettings, "swanstation_GPU_MSAA", "msaa", "1");
            BindBoolFeatureOn(coreSettings, "swanstation_GPU_ScaledDithering", "scaled_dithering", "true", "false");
            BindBoolFeature(coreSettings, "swanstation_GPU_TrueColor", "truecolor", "true", "false");
            BindBoolFeatureOn(coreSettings, "swanstation_BIOS_PatchFastBoot", "skip_bios", "true", "false");
            BindFeature(coreSettings, "swanstation_CPU_ExecutionMode", "swanstation_cpucore", "Interpreter");
            BindFeature(coreSettings, "swanstation_MemoryCards_Card1Type", "swanstation_memcard1", "Libretro");
            BindFeature(coreSettings, "swanstation_MemoryCards_Card2Type", "swanstation_memcard2", "None");

            // PGXP
            if (SystemConfig.isOptSet("swanstation_pgxp") && SystemConfig.getOptBoolean("swanstation_pgxp"))
            {
                coreSettings["swanstation_GPU_PGXPEnable"] = "true";
                coreSettings["swanstation_GPU_PGXPCulling"] = "true";
                coreSettings["swanstation_GPU_PGXPTextureCorrection"] = "true";
            }
            else
            {
                coreSettings["swanstation_GPU_PGXPEnable"] = "false";
                coreSettings["swanstation_GPU_PGXPCulling"] = "false";
                coreSettings["swanstation_GPU_PGXPTextureCorrection"] = "false";
            }

            // BIOS
            if (!SystemConfig.getOptBoolean("swanstation_original_bios"))
            {
                string biosFile = Path.Combine(AppConfig.GetFullPath("bios"), "psxonpsp660.bin");
                if (File.Exists(biosFile))
                {
                    coreSettings["swanstation_BIOS_PathNTSCJ"] = "psxonpsp660.bin";
                    coreSettings["swanstation_BIOS_PathNTSCU"] = "psxonpsp660.bin";
                    coreSettings["swanstation_BIOS_PathPAL"] = "psxonpsp660.bin";
                }
                else if (File.Exists(Path.Combine(AppConfig.GetFullPath("bios"), "ps1_rom.bin")))
                {
                    coreSettings["swanstation_BIOS_PathNTSCJ"] = "ps1_rom.bin";
                    coreSettings["swanstation_BIOS_PathNTSCU"] = "ps1_rom.bin";
                    coreSettings["swanstation_BIOS_PathPAL"] = "ps1_rom.bin";
                }
                else
                {
                    coreSettings["swanstation_BIOS_PathNTSCJ"] = "scph5500.bin";
                    coreSettings["swanstation_BIOS_PathNTSCU"] = "scph5501.bin";
                    coreSettings["swanstation_BIOS_PathPAL"] = "scph5502.bin";
                }
            }
            else
            {
                coreSettings["swanstation_BIOS_PathNTSCJ"] = "scph5500.bin";
                coreSettings["swanstation_BIOS_PathNTSCU"] = "scph5501.bin";
                coreSettings["swanstation_BIOS_PathPAL"] = "scph5502.bin";
            }

            // Controls
            for (int i = 1; i < 5; i++)
            {
                string cPlayerType = "swanstation_controller_p" + i;
                
                if (SystemConfig.isOptSet(cPlayerType) && !string.IsNullOrEmpty(SystemConfig[cPlayerType]))
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig[cPlayerType];
                else
                    retroarchConfig["input_libretro_device_p" + i] = "1";
            }
            if (SystemConfig["swanstation_controller_p2"] == "258")
                retroarchConfig["input_player2_mouse_index"] = "0";

            if (SystemConfig.isOptSet("swanstation_controller_p4") && !string.IsNullOrEmpty(SystemConfig["swanstation_controller_p4"]))
            {
                for (int i = 5; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["swanstation_controller_p4"];
                }
            }
            else
            {
                for (int i = 5; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            BindFeature(coreSettings, "swanstation_Controller_AnalogCombo", "swanstation_Controller_AnalogCombo", "4");

            if (Controllers.Count > 5)
                coreSettings["swanstation_ControllerPorts_MultitapMode"] = "BothPorts";
            else if (Controllers.Count > 2)
                coreSettings["swanstation_ControllerPorts_MultitapMode"] = "Port1Only";
            else
                coreSettings["swanstation_ControllerPorts_MultitapMode"] = "Disabled";

            if (SystemConfig.isOptSet("psx_gunport2") && SystemConfig.getOptBoolean("psx_gunport2"))
                SetupLightGuns(retroarchConfig, "260", core, 2);
            else
                SetupLightGuns(retroarchConfig, "260", core);

            // Disable multitap in case of lightgun
            if (SystemConfig.isOptSet("use_guns") && SystemConfig.getOptBoolean("use_guns"))
                coreSettings["swanstation_ControllerPorts_MultitapMode"] = "Disabled";
        }

        private void ConfigureTGBDual(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "tgbdual")
                return;

            if (system == "gb2players" || system == "gbc2players")
            {
                coreSettings["tgbdual_gblink_enable"] = "enabled";
                BindFeature(coreSettings, "tgbdual_screen_placement", "tgbdual_screen_placement", "left-right");
            }
            else if (system != "gb2players" && system != "gbc2players")
                coreSettings["tgbdual_gblink_enable"] = "disabled";
        }

        private void ConfigureTheodore(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "theodore")
                return;

            coreSettings["theodore_autorun"] = "enabled";
        }

        private void ConfigureTyrquake(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "tyrquake")
                return;

            BindFeature(coreSettings, "tyrquake_resolution", "quake_resolution", "320x200");

            // Controls
            BindFeatureSlider(coreSettings, "tyrquake_analog_deadzone", "quake_analog_deadzone", "15");
            BindBoolFeature(coreSettings, "tyrquake_invert_y_axis", "quake_invert_y_axis", "enabled", "disabled");
            BindBoolFeature(coreSettings, "tyrquake_rumble", "quake_rumble", "enabled", "disabled");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "quake_device_type", "1");

            // Keyboard + mouse: give the whole keyboard to the core (Escape, Space, F1... are RetroArch shortcuts otherwise, Scroll Lock toggles them back) and grab the mouse
            if (SystemConfig["quake_device_type"] == "3")
            {
                retroarchConfig["input_auto_game_focus"] = "1";
                retroarchConfig["input_auto_mouse_grab"] = "true";
            }
        }

        private void ConfigureVBoyColor(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "vboycolor")
                return;

            BindFeature(coreSettings, "vb_cpu_emulation", "vb_cpu_emulation", "fast");

            // Colors: each palette is used only by its color mode
            BindFeature(coreSettings, "vboycolor_colors", "vboycolor_colors", "game");
            BindFeature(coreSettings, "vboycolor_multicolor", "vboycolor_multicolor", "Arcade");
            BindFeature(coreSettings, "vboycolor_gradient", "vboycolor_gradient", "Jade");
            BindFeature(coreSettings, "vboycolor_tint", "vboycolor_tint", "Red");
            BindBoolFeatureOn(coreSettings, "vboycolor_packs", "vboycolor_packs", "enabled", "disabled");

            // 3D: both eyes side by side or stacked do not fit a bezel
            string mode = SystemConfig.GetValueOrDefault("vboycolor_3d", "off");
            coreSettings["vboycolor_3d"] = mode;

            if (mode.StartsWith("side-by-side") || mode.StartsWith("top-bottom") || mode == "cross-eyed")
                SystemConfig["bezel"] = "none";

            BindFeature(coreSettings, "vb_right_analog_to_digital", "vboycolor_right_analog", "enabled");
            BindBoolFeature(coreSettings, "vb_opposite_directions", "vb_opposite_directions", "enabled", "disabled");
        }

        private void ConfigureVecx(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "vecx")
                return;

            BindFeature(coreSettings, "vecx_res_multi", "vecx_res_multi", "1");
            BindBoolFeature(coreSettings, "vecx_use_hw", "vecx_use_hw", "Hardware", "Software");
        }

        private void Configurevice(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "vice_x64" && core != "vice_xvic" && core != "vice_xplus4" && core != "vice_x128" && core != "vice_x64sc" && core != "vice_xpet")
                return;

            string[] viceGuns = { "11", "12", "13", "14", "15", "16" };

            // Common Vice features
            coreSettings["vice_audio_options_display"] = "enabled";
            BindBoolFeatureOn(coreSettings, "vice_warp_boost", "warp_boost", "enabled", "disabled");
            BindBoolFeature(coreSettings, "vice_autoloadwarp", "vice_autoloadwarp", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "vice_drive_true_emulation", "vice_drive_true_emulation", "enabled", "disabled");
            BindFeature(coreSettings, "vice_aspect_ratio", "vice_aspect_ratio", "auto");
            BindFeature(coreSettings, "vice_crop", "vice_crop", "auto");
            BindFeature(coreSettings, "vice_crop_mode", "vice_crop_mode", "both");
            BindFeature(coreSettings, "vice_gfx_colors", "vice_gfx_colors", "16bit");

            // JiffyDOS (x64, x64sc, x128): only enabled when its kernal and 1541 ROMs are in bios\vice
            if (core == "vice_x64" || core == "vice_x64sc" || core == "vice_x128")
            {
                string viceBios = Path.Combine(AppConfig.GetFullPath("bios"), "vice");
                var jiffyRoms = new List<string> { core == "vice_x128" ? "JiffyDOS_C128.bin" : "JiffyDOS_C64.bin", "JiffyDOS_1541-II.bin" };

                // C64 mode of the C128 uses the C64 JiffyDOS kernal
                if (core == "vice_x128" && SystemConfig.getOptBoolean("vice_c128_go64"))
                    jiffyRoms.Add("JiffyDOS_C64.bin");

                bool jiffyDos = SystemConfig.getOptBoolean("vice_jiffydos") && jiffyRoms.All(r => File.Exists(Path.Combine(viceBios, r)));
                if (SystemConfig.getOptBoolean("vice_jiffydos") && !jiffyDos)
                    SimpleLogger.Instance.Warning("[Generator] JiffyDOS ROMs missing in bios\\vice, JiffyDOS disabled.");

                coreSettings["vice_jiffydos"] = jiffyDos ? "enabled" : "disabled";
            }

            // vice_x64 specific features
            if (core == "vice_x64" || core == "vice_x64sc")
            {
                // PAL by default: most C64 software is European, 'auto' switches to NTSC with (USA), (Japan) or NTSC file name tags
                BindFeature(coreSettings, "vice_c64_model", "c64_model", "C64 PAL auto");
                BindFeature(coreSettings, "vice_ram_expansion_unit", "vice_ram_expansion_unit", "none");
                BindFeature(coreSettings, "vice_external_palette", "vice_external_palette", "colodore");
            }

            // vice_xvic specific features
            else if (core == "vice_xvic")
            {
                // Automatic memory expansion: from PRG size or (8k) style file name tags
                BindFeature(coreSettings, "vice_vic20_model", "vic20_model", "VIC20 PAL auto");
                BindFeature(coreSettings, "vice_vic20_memory_expansions", "vic20_memexpansion", "auto");
                BindFeature(coreSettings, "vice_vic20_external_palette", "vic20_palette", "colodore_vic");
            }

            // vice_xplus4 specific features
            else if (core == "vice_xplus4")
            {
                // PAL by default: most C16 / Plus/4 software is European
                bool c16 = system == "c16";
                BindFeature(coreSettings, "vice_plus4_model", "vice_plus4_model", c16 ? "C16 PAL" : "PLUS4 PAL");
                BindFeature(coreSettings, "vice_plus4_external_palette", "vice_plus4_external_palette", "colodore_ted");
            }

            // vice_x128 specific features
            else if (core == "vice_x128")
            {
                BindFeature(coreSettings, "vice_c128_model", "vice_c128_model", "C128 PAL auto");
                BindBoolFeature(coreSettings, "vice_c128_go64", "vice_c128_go64", "enabled", "disabled");
                BindFeature(coreSettings, "vice_c128_video_output", "vice_c128_video_output", "VICII");
                BindFeature(coreSettings, "vice_c128_ram_expansion_unit", "vice_c128_ram_expansion_unit", "none");
                BindFeature(coreSettings, "vice_external_palette", "vice_external_palette", "colodore");
            }

            // vice_xpet specific features
            else if (core == "vice_xpet")
            {
                BindFeature(coreSettings, "vice_pet_model", "vice_pet_model", "8032");
                BindFeature(coreSettings, "vice_pet_external_palette", "vice_pet_external_palette", "default");
            }

            // Controls
            BindFeature(coreSettings, "vice_retropad_options", "vice_retropad_options", "disabled");
            BindFeature(coreSettings, "vice_joyport", "vice_joyport", "2");
            BindFeature(retroarchConfig, "input_libretro_device_p1", "vice_controller1", "1");
            BindFeature(retroarchConfig, "input_libretro_device_p2", "vice_controller2", "1");
            BindFeature(coreSettings, "vice_joyport_type", "vice_joyport_type", "1");

            // Light pens and light guns only work in control port 1 (C64, C128) or the single VIC-20 port, Plus/4 and PET have none
            if (SystemConfig.getOptBoolean("use_guns") && core != "vice_xplus4" && core != "vice_xpet")
            {
                string devType = "1";
                if (SystemConfig.isOptSet("vice_controller1") && !string.IsNullOrEmpty(SystemConfig["vice_controller1"]))
                    devType = SystemConfig["vice_controller1"];

                // VICE reads the light pen from the player 1 pointer
                coreSettings["vice_joyport"] = "1";
                SetupLightGuns(retroarchConfig, devType, core, 1);

                if (!SystemConfig.isOptSet("vice_joyport_type") || !viceGuns.Contains(SystemConfig["vice_joyport_type"]))
                    coreSettings["vice_joyport_type"] = "11";
            }
        }

        private Dictionary<string, string> jaguarPro = new Dictionary<string, string>()
        {
            { "a", "btn_a" },
            { "analog_ld", "---" },
            { "analog_ll", "num_1" },
            { "analog_lr", "num_3" },
            { "analog_lu", "num_2" },
            { "analog_rd", "num_0" },
            { "analog_rl", "---" },
            { "analog_rr", "---" },
            { "analog_ru", "num_5" },
            { "b", "btn_b" },
            { "down", "down" },
            { "l1", "num_7" },
            { "l2", "num_4" },
            { "l3", "star" },
            { "left", "left" },
            { "r1", "num_9" },
            { "r2", "num_6" },
            { "r3", "hash" },
            { "right", "right" },
            { "select", "pause" },
            { "start", "option" },
            { "up", "up" },
            { "x", "num_8" },
            { "y", "btn_c" }
        };

        private void ConfigureVirtualJaguar(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "virtualjaguar")
                return;

            BindBoolFeature(coreSettings, "virtualjaguar_usefastblitter", "usefastblitter", "enabled", "disabled");
            BindBoolFeature(coreSettings, "virtualjaguar_pal", "vj_pal", "enabled", "disabled");
            BindFeature(coreSettings, "virtualjaguar_internal_resolution", "virtualjaguar_internal_resolution", "1x");
            BindBoolFeature(coreSettings, "virtualjaguar_true_color", "virtualjaguar_true_color", "enabled", "disabled");
            BindFeature(coreSettings, "virtualjaguar_m68k_clock_scale", "virtualjaguar_m68k_clock_scale", "1x");
            BindFeature(coreSettings, "virtualjaguar_risc_clock_scale", "virtualjaguar_risc_clock_scale", "1x");

            // Real BIOS: cartridges use virtualjaguar_bios, CD content uses the CD boot mode
            BindBoolFeature(coreSettings, "virtualjaguar_bios", "bios_vj", "enabled", "disabled");
            BindBoolFeature(coreSettings, "virtualjaguar_cd_boot_mode", "bios_vj", "bios", "hle");
            BindFeature(coreSettings, "virtualjaguar_cd_read_speed", "virtualjaguar_cd_read_speed", "2x");

            // Peripheral plugged in each port (auto = standard joypad)
            BindFeature(coreSettings, "virtualjaguar_p1_device", "virtualjaguar_p1_device", "auto");
            BindFeature(coreSettings, "virtualjaguar_p2_device", "virtualjaguar_p2_device", "auto");

            // Controls use core options for pro controller
            if (SystemConfig.isOptSet("virtualjaguar_procontroller") && SystemConfig.getOptBoolean("virtualjaguar_procontroller") && SystemConfig["disableautocontrollers"] != "1")
            {
                _noRemap = true;
                coreSettings["virtualjaguar_alt_inputs"] = "enabled";

                for (int i = 1; i < 3; i++)
                {
                    string reptropad = "virtualjaguar_p" + i + "_retropad_";

                    foreach (var key in jaguarPro)
                        coreSettings[reptropad + key.Key] = key.Value;
                }
            }
            else if (SystemConfig["disableautocontrollers"] != "1")
            {
                coreSettings["virtualjaguar_alt_inputs"] = "disabled";

                for (int i = 1; i < 3; i++)
                {
                    string reptropad = "virtualjaguar_p" + i + "_retropad_";

                    foreach (var key in jaguarPro)
                        coreSettings[reptropad + key.Key] = "---";
                }
            }
        }

        private void ConfigureVitaquake2(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "vitaquake2" && core != "vitaquake2-rogue" && core != "vitaquake2-xatrix" && core != "vitaquake2-zaero")
                return;

            // Video settings
            BindFeature(coreSettings, "vitaquakeii_resolution", "vitaquakeii_resolution", "960x544");
            BindFeature(coreSettings, "vitaquakeii_renderer", "vitaquakeii_renderer", "opengl");
            BindBoolFeature(coreSettings, "vitaquakeii_gl_shadows", "vitaquakeii_gl_shadows", "enabled", "disabled");
            BindFeature(coreSettings, "vitaquakeii_gl_texture_filtering", "vitaquakeii_gl_texture_filtering", "nearest_hq");
            BindFeature(coreSettings, "vitaquakeii_hand", "vitaquakeii_hand", "right");
            BindFeature(coreSettings, "vitaquakeii_xhair", "vitaquakeii_xhair", "cross");

            // user interface
            BindBoolFeature(coreSettings, "vitaquakeii_fps", "vitaquakeii_fps", "enabled", "disabled");

            // Controls (the core inverts the Y axis when vitaquakeii_invert_y_axis is disabled)
            BindBoolFeature(coreSettings, "vitaquakeii_invert_y_axis", "vitaquakeii_invert_y_axis", "disabled", "enabled");
            BindFeatureSlider(coreSettings, "vitaquakeii_analog_deadzone", "vitaquakeii_analog_deadzone", "15");
            BindBoolFeature(coreSettings, "vitaquakeii_rumble", "vitaquakeii_rumble", "enabled", "disabled");
            BindBoolFeature(coreSettings, "vitaquakeii_aimfix", "vitaquakeii_aimfix", "enabled","disabled");

            BindFeatureSlider(coreSettings, "vitaquakeii_mouse_sensitivity", "vitaquakeii_mouse_sensitivity", "3.0", 1);
            BindFeature(retroarchConfig, "input_libretro_device_p1", "quake2_device_type", "1");

            // Keyboard + mouse: give the whole keyboard to the core (Escape, Space, F1... are RetroArch shortcuts otherwise, Scroll Lock toggles them back) and grab the mouse
            if (SystemConfig["quake2_device_type"] == "3")
            {
                retroarchConfig["input_auto_game_focus"] = "1";
                retroarchConfig["input_auto_mouse_grab"] = "true";
            }
        }

        private void Configurex1(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "x1")
                return;

            BindFeature(coreSettings, "X1_RESOLUTE", "x1_resolute", "LOW");
            BindFeature(coreSettings, "X1_ROMTYPE", "x1_romtype", "X1");
            BindFeature(coreSettings, "X1_KEY_MODE", "x1_keymode", "Keyboard");

            // Without "Joy Reverse", button 1 (main fire) is on south and button 2 on east
            coreSettings["X1_BTN_MODE"] = "OFF";
        }

        private void ConfigureYabause(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "yabause")
                return;
        }

        private void ConfigureYabasanshiro(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "yabasanshiro")
                return;

            BindFeature(coreSettings, "yabasanshiro_resolution_mode", "yabasanshiro_resolution_mode", "original");
            BindFeature(coreSettings, "yabasanshiro_addon_cart", "yabasanshiro_addon_cart", "4M_extended_ram");
            BindFeature(coreSettings, "yabasanshiro_system_language", "yabasanshiro_system_language", "english");
            BindBoolFeature(coreSettings, "yabasanshiro_force_hle_bios", "yabasanshiro_force_hle_bios", "enabled", "disabled");
            BindBoolFeature(coreSettings, "yabasanshiro_frameskip", "yabasanshiro_frameskip", "enabled", "disabled");

            if (SystemConfig.isOptSet("yabasanshiro_multitap") && !string.IsNullOrEmpty(SystemConfig["yabasanshiro_multitap"]))
            {
                switch (SystemConfig["yabasanshiro_multitap"])
                {
                    case "disabled":
                        coreSettings["yabasanshiro_multitap_port1"] = "disabled";
                        coreSettings["yabasanshiro_multitap_port2"] = "disabled";
                        break;
                    case "port1":
                        coreSettings["yabasanshiro_multitap_port1"] = "enabled";
                        coreSettings["yabasanshiro_multitap_port2"] = "disabled";
                        break;
                    case "port2":
                        coreSettings["yabasanshiro_multitap_port1"] = "disabled";
                        coreSettings["yabasanshiro_multitap_port2"] = "enabled";
                        break;
                    case "ports":
                        coreSettings["yabasanshiro_multitap_port1"] = "enabled";
                        coreSettings["yabasanshiro_multitap_port2"] = "enabled";
                        break;
                }
            }

            // Controls
            if (SystemConfig.isOptSet("yabasanshiro_controller") && !string.IsNullOrEmpty(SystemConfig["yabasanshiro_controller"]))
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["yabasanshiro_controller"];
                }
            }
            else
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }
        }

        private void ConfigureYmir(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "ymir")
                return;

            BindFeature(coreSettings, "ymir_region", "ymir_region", "auto");
            BindFeature(coreSettings, "ymir_cartridge", "ymir_cartridge", "auto");
            BindBoolFeature(coreSettings, "ymir_sh2_cache", "ymir_sh2_cache", "enabled", "disabled");
            BindBoolFeature(coreSettings, "ymir_deinterlace", "ymir_deinterlace", "enabled", "disabled");

            // Controls
            if (SystemConfig.isOptSet("ymir_controller") && !string.IsNullOrEmpty(SystemConfig["ymir_controller"]))
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = SystemConfig["ymir_controller"];
                }
            }
            else
            {
                for (int i = 1; i < 9; i++)
                {
                    retroarchConfig["input_libretro_device_p" + i] = "1";
                }
            }

            // guns
            string guntype = "4";
            if (SystemConfig.isOptSet("ymir_guntype") && !string.IsNullOrEmpty(SystemConfig["ymir_guntype"]))
                guntype = SystemConfig["ymir_guntype"];

            SetupLightGuns(retroarchConfig, guntype, core);
        }

        private void ConfigureZc255(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "zc255")
                return;

            // Engine data, soundfont and sound effects are embedded in the DLL: nothing is needed in the bios folder

            // Same key as the ZQuest Classic standalone, so both emulators of the system share the choice
            if (SystemConfig.getOptBoolean("zc_swap_buttons"))
            {
                coreSettings["zc255_ab_layout"] = "swapped";
                coreSettings["zc255_xy_layout"] = "swapped";
            }
            else
            {
                coreSettings["zc255_ab_layout"] = "normal";
                coreSettings["zc255_xy_layout"] = "normal";
            }

            // Core default is off, but most users expect the stick to move the hero
            BindBoolFeatureOn(coreSettings, "zc255_analog_dpad", "zc_analog_dpad", "enabled", "disabled");

            // Never leave a pending "clear saved progress" request in the global core options file
            coreSettings["zc255_clear_progress"] = "keep";

            // Cheat options (zc255_cheats_enabled, invulnerability, walls, R2 refills) are not bound:
            // they stay editable in RetroArch Quick Menu > Core Options and are kept between sessions
        }

        private void ConfigureZcdi(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "zcdi")
                return;

            BindFeature(coreSettings, "zcdi_preferred_bios", "zcdi_region", "ntsc");
            BindBoolFeatureOn(coreSettings, "zcdi_auto_play", "zcdi_auto_play", "on", "off");
            coreSettings["zcdi_dvc_enabled"] = "auto";      // DVC titles need vmpega.rom in the bios folder
            coreSettings["zcdi_nvram_mode"] = "per_disc";

            // The core loads cdi200.rom (NTSC) / cdi220b.rom (PAL) from the bios root: take them from MAME's cdimono1.zip when missing
            string biosPath = AppConfig.GetFullPath("bios");
            if (!string.IsNullOrEmpty(biosPath))
            {
                string mameBios = new[] { Path.Combine(biosPath, "cdimono1.zip"), Path.Combine(biosPath, "same_cdi", "bios", "cdimono1.zip") }.FirstOrDefault(File.Exists);
                if (mameBios != null)
                {
                    foreach (string rom in new[] { "cdi200.rom", "cdi220b.rom" })
                    {
                        if (File.Exists(Path.Combine(biosPath, rom)))
                            continue;

                        try { EmulatorLauncher.Common.Compression.Zip.Extract(mameBios, biosPath, rom); }
                        catch (Exception ex) { SimpleLogger.Instance.Error("[zcdi] Failed to extract " + rom + ": " + ex.Message); }
                    }
                }
            }

            // Controls: port 2 only reacts to its own device ids (257 gamepad, 258 mouse), the core default is no device
            BindFeature(retroarchConfig, "input_libretro_device_p1", "zcdi_controller1", "1");
            if (Features.IsSupported("zcdi_controller2"))
            {
                string p2Default = this.Controllers.Any(c => c.PlayerIndex == 2) ? "257" : "0";
                retroarchConfig["input_libretro_device_p2"] = SystemConfig.GetValueOrDefault("zcdi_controller2", p2Default);
            }

            // Peacekeeper light gun, port 1 only
            SetupLightGuns(retroarchConfig, "4", core);
        }

        private void ConfigureZEsarPCW(ConfigFile retroarchConfig, ConfigFile coreSettings, string system, string core)
        {
            if (core != "zesarpcw")
                return;

            // System
            BindFeature(coreSettings, "zesarpcw_model", "zesarpcw_model", "PCW8512 (512K)");
            BindBoolFeatureOn(coreSettings, "zesarpcw_cpm_autolaunch", "zesarpcw_cpm_autolaunch", "enabled", "disabled");

            // Video
            BindFeature(coreSettings, "zesarpcw_colour_mode", "zesarpcw_colour_mode", "[0] Monochrome (native) [720x256]");
            BindBoolFeatureOn(coreSettings, "zesarpcw_allow_videomode_change", "zesarpcw_allow_videomode_change", "enabled", "disabled");
            BindFeature(coreSettings, "zesarpcw_cga_palette", "zesarpcw_cga_palette", "Green/Red/Brown");
            BindFeature(coreSettings, "zesarpcw_crop", "zesarpcw_crop", "disabled");
            BindFeature(coreSettings, "zesarpcw_phosphor", "zesarpcw_phosphor", "Green");

            // Audio
            BindBoolFeatureOn(coreSettings, "zesarpcw_ay_chip", "zesarpcw_ay_chip", "enabled", "disabled");
            BindBoolFeatureOn(coreSettings, "zesarpcw_beeper", "zesarpcw_beeper", "enabled", "disabled");
            BindBoolFeature(coreSettings, "zesarpcw_fdc_sound", "zesarpcw_fdc_sound", "enabled", "disabled");
            BindFeature(coreSettings, "zesarpcw_audio_rate", "zesarpcw_audio_rate", "15600 Hz (native)");

            // On-screen keyboard on L3 by default : SELECT is the RetroArch hotkey
            BindFeature(coreSettings, "zesarpcw_osk_button", "zesarpcw_osk_button", "L3");
            BindFeature(coreSettings, "zesarpcw_osk_layout", "zesarpcw_osk_layout", "UK");
            BindFeature(coreSettings, "zesarpcw_osk_transparent", "zesarpcw_osk_transparent", "Solid - Full");
            BindFeature(coreSettings, "zesarpcw_osk_release", "zesarpcw_osk_release", "60 ms");

            // Custom mapping is set in the RetroArch menu : only written when chosen in ES
            if (SystemConfig.isOptSet("zesarpcw_keyboard_mapping"))
                coreSettings["zesarpcw_keyboard_mapping"] = SystemConfig["zesarpcw_keyboard_mapping"];
        }
        #endregion
    }
}