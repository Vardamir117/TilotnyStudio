using System;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Xml;
using System.Drawing;
using System.Windows.Forms;

//todo wrap file reading in exceptions to say which file it is

//https://modtools.petrolution.net/docs/MegFileFormat 
//todo not finding cin_projectiles in vanilla, not handiling weapons swap that defines two projectiles
//ideally read the first and set linked obejct of swap ability to second, enable somehow

//todo make slightly altered unittocompanies for gunship squadrons. Gunships should probably be in space units
//alternatively, make it operate on the full list rather than sorted sublists

//Recurse fighter files if they have inheritance
//Store conditions: tech level (also xml), era, research, faction/alias. When evaluating fighter count use 0, not researched, and native or (Empire slot if it doesn't exist)
//Generate the relevant constraints (always faction) for the subunit view (e.g. if Bwing/E, then add it to research dropdown) and let settings be done accordingly
//STANDARD fighters are simply shown as is but file contents are on lookup page. Until I get ambitious enough to parse the files. For arbitrary globals with global name as constraint?
//Standard can be taken into account on subsquad by simply seeing if the file contains the unit name + "_squadron" or don't search quotes. Or even better, search for contents of subunit listbox, which tells you fighter squadrons that conatin it
//For fighter units search all squadrons, limit squadron types to exacty name/ STANARD_HALF if half
//Affil also controls subsquad where used box. Hero "affils" will updated by custom esque expansion anyway
//add unit/hero/structure radio to where used. Go ahead and parse the latter two? Hero can cover ground and space with the open tab telling me which

//convert various touppers and tolowers to String.Equals(, , StringComparison.OrdinalIgnoreCase) for that sweet microoptimization in key locations

//reqfile should be folded into the general system used for other required files

public static class SharedFunctions
{
    public static string UpOneFolder(string Path)
    {
        try
        {
            return Path.Substring(0, Path.LastIndexOf("\\"));
        }
        catch
        {
            MessageBox.Show("There was a error trying to go up a a folder on path: " + Path);
            return Path;
        }
    }

    public static string LastFolderOrFile(string Path)
    {
        return Path.Substring(Path.LastIndexOf("\\") + 1, Path.Length - Path.LastIndexOf("\\") - 1);
    }

    public static string Extension(string Path)
    {
        return Path.Substring(Path.LastIndexOf(".") + 1, Path.Length - Path.LastIndexOf(".") - 1);
    }

    public static string RemoveTopLevelFolder(string Path)
    {
        return Path.Substring(Path.IndexOf("\\") + 1, Path.Length - Path.IndexOf("\\") - 1);
    }

    public static string ReadErrorDocumentation()
    {
        return "Files that cannot be located\nText Entries that cannot be located for units and planets\nInvalid projectile types\nUnknown unit abilities\nXML errors in GC files\nBombers that do not have a Land_Bomber_Type\nInvalid Land_Bomber_Type\nLand_Bomber_Type without a model file/undefined model\nLand_Bomber_Type missing LANDBOMBER_LOCOMOTOR";
    }

    public static byte[] getFileFromMegs(string corePath, entities entities, bool log = false)
    {
        string upper = corePath.ToUpper();
        if (log) loadlog("Looking for MEG file " + upper);
        byte[] corenne = new byte[0];
        int hash = LookupUntemplateID(corePath); //todo benchmark aganst the usual hash lookup
        int fileIndex = entities.MEGentries.FindIndex(x => x.hash == hash);
        if (fileIndex > -1)
        {
            if (log) loadlog("Found MEG index");
            bool loopit = true;
            while (loopit)
            {
                int readhash = entities.MEGentries[fileIndex].hash;
                if (hash == readhash)
                {
                    if (upper == entities.MEGentries[fileIndex].filename)
                    {
                        if (log) loadlog("Found MEG file " + entities.MEGentries[fileIndex].filename);
                        loopit = false; //found matching hash and string
                        MEGentry entry = entities.MEGentries[fileIndex];
                        int megindex = entry.MEGid;
                        int start = entry.startindex;
                        int len = entry.length;
                        corenne = new byte[len];
                        Buffer.BlockCopy(entities.MEGdata[megindex], start, corenne, 0, len);
                        if (log) loadlog("Loaded MEG file " + entities.MEGentries[fileIndex].filename);
                    }
                    else fileIndex++; //Hash collision, see if the next matches
                }
                else
                {
                    if (log) loadlog("MEG index not found");
                    loopit = false;
                    fileIndex = -1; //there were only collisions
                }
            }
        }

        return corenne;
    }

    public static string readModTextOrMeg(string corepath, entities entities)
    {
        string corenne = "";

        string filepath = getModFile(corepath, entities);
        if (filepath != "") corenne = File.ReadAllText(filepath);
        else {
            byte[] megfile = SharedFunctions.getFileFromMegs(corepath, entities);
            if (megfile.Length > 0)
            {
                corenne = System.Text.Encoding.Default.GetString(megfile);
            }
            else
            {
                entities.readerrors += "\n" + corepath + " cannot be found in loose files or megs";
            }
        }

        return corenne;
    }

    public static string[] readModTextLinesOrMeg(string corepath, entities entities)
    {
        string[] corenne = new string[0];

        string filepath = getModFile(corepath, entities);
        if (filepath != "") corenne = File.ReadAllLines(filepath);
        else
        {
            byte[] megfile = SharedFunctions.getFileFromMegs(corepath, entities);
            if (megfile.Length > 0)
            {
                corenne = System.Text.Encoding.Default.GetString(megfile).Split('\n');
            }
            else
            {
                entities.readerrors += "\n" + corepath + " cannot be found in loose files or megs";
            }
        }

        return corenne;
    }

    public static byte[] readModBytesOrMeg(string corepath, entities entities, bool log = false)
    {
        byte[] corenne = new byte[0];

        string filepath = getModFile(corepath, entities);
        if (filepath != "") corenne = File.ReadAllBytes(filepath);
        else
        {
            byte[] megfile = SharedFunctions.getFileFromMegs(corepath, entities, log);
            if (megfile.Length > 0)
            {
                corenne = megfile;
            }
            else
            {
                entities.readerrors += "\n" + corepath + " cannot be found in loose files or megs";
            }
        }

        return corenne;
    }

    public static XmlDocument readModXmlOrMeg(string corepath, entities entities, bool log = false) //todo probably want a Lua/txt version eventually
    {
        XmlDocument doc = new XmlDocument();

        string filepath = getModFile(corepath, entities);
        if (filepath != "") doc.Load(filepath);
        else
        {
            byte[] megfile = SharedFunctions.getFileFromMegs(corepath, entities, log);
            if(megfile.Length > 0)
            {
                doc.Load(new MemoryStream(megfile));
            }
            else
            {
                entities.readerrors += "\n" + corepath + " cannot be found in loose files or megs";
            }
        }

        return doc;
    }

    public static string getModFile(string corepath, entities entities)
    {
        try
        {
            string corenne = "";
            foreach (string modpath in entities.modpaths)
            {
                string test = Path.Combine(modpath, corepath);
                if (File.Exists(test))
                {
                    corenne = test;
                    break;
                }
            }
            return corenne;
        }
        catch { return ""; }
    }

    public static List<string> getModFiles(string corepath, string extension, entities entities)
    {
        List<string> corenne = new List<string>();
        List<string> prefound = new List<string>();
        for (int i = 0; i < entities.modpaths.Count; i++)
        {
            string test = Path.Combine(entities.modpaths[i], corepath);
            string[] tests = new string[0];
            try
            {
                tests = Directory.GetFiles(test, extension, SearchOption.AllDirectories);
            }
            catch { } //It cannot be guaranteed that the subdirectory exists in all mods, but it should exist in some if the modpaths are set reasonably
            foreach (string file in tests)
            {
                string truncated = file.Replace(entities.modpaths[i], "");
                if (i == 0 || !prefound.Contains(truncated))
                {
                    prefound.Add(truncated);
                    corenne.Add(file);
                }
            }
        }
        return corenne;
    }

    public static string Find_Text_Entry(string textid, entities entities)
    {//todo redo with CRC
        foreach (Text_Entry entry in entities.Text)
        {
            if (entry.identifier == textid)
            {
                return entry.entry;
            }
        }
        return textid;
    }

    public static bool Text_Entry_Exists(string textid, entities entities)
    {
        uint crc = Text_Entry.calculateCRC(textid); //crc is much faster than comparing strings
        return entities.Text.Exists(s => s.crc == crc);
    }

    public static string removeLuaComment(string line)
    {
        string nocomment = line;
        int comm = nocomment.IndexOf("--");
        if (comm >= 0)
        {
            nocomment = nocomment.Substring(0, comm);
        }
        return nocomment;
    }

    public static string fullTrim(string input)
    {
        return input.Replace(" ", "").Replace("\t", "").Replace("\r", "").Replace("\n", "");
    }

    public static string[] ReadWhiteSpaceAsCommas(string input)
    {
        string corenne = input.Trim().Replace(" ", ",").Replace("\t", ",").Replace("\r", ",").Replace("\n", ",");
        while (corenne.Contains(",,"))
        {
            corenne = corenne.Replace(",,", ",");
        }
        return corenne.Trim(',').Split(',');
    }

    public static string SerializeStringArray(string[] strings)
    {
        string corenne = "";
        bool furst = true;
        foreach(string str in strings)
        {
            if (furst) furst = false;
            else corenne += ", ";
            corenne += str;
        }
        return corenne;
    }

    public static string SerializeStringArray(List<string> strings)
    {
        string corenne = "";
        bool furst = true;
        foreach (string str in strings)
        {
            if (furst) furst = false;
            else corenne += ", ";
            corenne += str;
        }
        return corenne;
    }

    public static int[] ReadXMLCSV(string input)
    {
        string[] split = input.Split(',');
        int[] corenne = new int[split.Length];
        for (int i = 0; i < split.Length; i++)
        {
            corenne[i] = Convert.ToInt32(split[i].Trim());
        }
        return corenne;
    }
    public static string[] ReadXMLCSString(string input)
    {
        string[] split = input.Split(',');
        string[] corenne = new string[split.Length];
        for (int i = 0; i < split.Length; i++)
        {
            corenne[i] = split[i].Trim();
        }
        return corenne;
    }
    public static string ArmorTypeString(string input)
    {
        string corenne = input.Substring(input.IndexOf("_") + 1, input.Length - input.IndexOf("_") - 1).Replace("_", " ");
        corenne = System.Text.RegularExpressions.Regex.Replace(corenne, "[A-Z]", " $0");

        if (corenne == "") return corenne;
        return " (" + corenne.Substring(1, corenne.Length - 1) + ")";
    }

    public static string[] SplitXMLWhitespaceList (string list)
    {
        if (list is null) return new string[0];
        string trimmedtt = list.Trim();
        trimmedtt = trimmedtt.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
        while (trimmedtt.Contains("  ")) trimmedtt = trimmedtt.Replace("  ", " ");
        return trimmedtt.Split(' ');
    }

    public static faction FactionFromCodeName(string codename, entities entities)
    {
         return entities.factions.FirstOrDefault(s => String.Equals(s.codename, codename, StringComparison.OrdinalIgnoreCase));
    }

    public static string FactionNameFromCode(string codename, entities entities)
    {
        if (codename == "CCoGM") return codename;
        faction fac = entities.factions.FirstOrDefault(s => String.Equals(s.codename, codename, StringComparison.OrdinalIgnoreCase));
        return fac.textname;
    }

    public static string getLoadQuote(entities entities)
    {
        Random rnd = new Random();
        for (int i = 0; i < 1000; i++) //Don't search too long
        {
            string quote = entities.Text[rnd.Next(0, entities.Text.Count - 1)].entry;
            if (quote.Length > 149)
            {//any filtering based on id or entry goes in this if
                return quote;
            }
        }
        return "Sorry, you got really unlucky when trying to find an interesting text from the mod";
    }

    public static float getWeapMultiplier(string type, WeaponMods weap, bool shield)
    {
        if (!(weap.weaponType is null))
        {
            List<ArmorMod> src = weap.HpMods;
            if (shield) src = weap.ShieldMods;
            foreach (ArmorMod armor in src)
            {
                if (armor.armorType == type) return armor.modifier;
            }
        }
        return 1;
    }

    public static WeaponMods GetWeaponMods(string type)
    {
        foreach (WeaponMods weaps in entities.ArmorMods)
        {
            if (weaps.weaponType == type)
            {
                return weaps;
            }
        }
        return new WeaponMods();
    }

    public static float getArmorMultiplier(string type, ArmorMods arms)
    {
        if(!(arms.armorType is null))
        {
            foreach (ArmorMod weapon in arms.WeaponMods)
            {
                if (weapon.armorType == type) return weapon.modifier;
            }
        }
        return 1;
    }

    public static ArmorMods GetArmorMods(string type)
    {
        foreach (ArmorMods arms in entities.ArmorIndexedMods)
        {
            if (arms.armorType == type)
            {
                return arms;
            }
        }
        return new ArmorMods();
    }

    public static void parseContainer(XmlNode unit, entities entities)
    {
        string name = unit.Attributes[0].Value;
        /*string garrison_type = "";
        int garrison_value = -1;

        XmlNode value = unit.SelectSingleNode("descendant::Garrison_Category");
        if (!(value is null))
        {
            if (!(value.LastChild is null))
            {
                garrison_type = value.LastChild.Value;
            }
        }
        value = unit.SelectSingleNode("descendant::Garrison_Value");
        if (!(value is null))
        {
            garrison_value = Int32.Parse(value.LastChild.Value);
        }

        container contain = new container
        {
            name = name,
            garrison_value = garrison_value,
            garrison_type = garrison_type,
        };

        entities.containers.Add(contain);*/
    }

    public static int ReadIntFromString(string input)
    {
        double temp = Double.Parse(input);
        return (int)Math.Floor(temp);
    }

    //Tri-state boolean for tags that variants may inherit: 1 = yes/true, -1 = anything else
    public static int ParseAutoResolveBool(string input)
    {
        string value = (input ?? "").Trim().ToLowerInvariant();
        return (value == "yes" || value == "true" || value == "1") ? 1 : -1;
    }

    public static bool parseUnit(XmlNode unit, entities entities, string file)
    {
        if (unit.LocalName == "Planet") return true;
        //Todo Eclipse hps failed completely for unclear reasons when using LastChild rather than InnerText. May want to switch all fields over?
        //last child includes comments, innertext does not
        string name = unit.Attributes[0].Value;
        try
        {
            //System.Xml.XmlNode value = unit.SelectSingleNode("descendant::Ship_Class");
            //if (!(value is null)){ //Filters out fighters but can also cause problems with gunships
            //    string check = value.LastChild.Value.ToLower();
            //    if (check == "fighter" || check == "bomber") return;
            //}
            string variant = "";
            string username = "";
            string shield_type = "";
            string armor_type = "";
            string[] planets = new string[0];
            string unitclass = "";
            string tooltip = "";
            string icon = "";
            string model = "";
            string transport = "";
            string garrison_type = "";
            string locomotor_type = "";
            string container = "";
            string bombingRunUnit = "";
            string deathAnim = "";
            List<string> terrainMaps = new List<string>();
            int crew = -1;
            int shield = -1;
            float regen = -1;
            int hp = -1;
            float speed = -1;
            float min_speed = -1;
            float accel = -1;
            float turn = -1;
            float range = -1;
            int techlevel = -1;
            bool hero = false;
            bool nocalc = false;
            int namedhero = 0;
            int superweaponkiller = 0;
            string uniquespaceunit = "";
            string uniquegroundunit = "";
            int locked = -1;
            int cost = -1;
            int buildtime = -1;
            int skirmcost = -1;
            float skirmbuildtime = -1;
            float maintenance = -1;
            float cp = -1;
            int limit_concurrent = -2; //Unlike most fields, -1 is a valid and even important value on limits
            int limit_lifetime = -2;
            int limit_planet = -2;
            int pop = -1;
            int percompany = -1;
            int gui_row = -1;
            int garrison_slots = -1;
            int garrison_value = -1;
            int length = -1;
            float crew_efficiency = -1;
            int bounty = -1;
            string reqstructures = null;
            string reqorbit = "";
            string BTS = "";
            float hyperspaceSpeed = -1;
            string highlight = "";
            hardpoint builtin = new hardpoint();
            List<string> categories = new List<string>();
            List<string> affiliations = new List<string>();
            List<string> companyunits = new List<string>();
            string[] Hardpoints = new string[0];
            List<string> flags = new List<string>();
            List<string> behaviors = new List<string>();
            List<string> modebehaviors = new List<string>();
            List<ability> abilities = new List<ability>();
            List<unitability> unitabilities = new List<unitability>();
            List<garrison_entry> garrison = new List<garrison_entry>();
            string[] basicSFXEvents = new string[(int)basicSoundTypes.Max];
            int[] basicSFXEvents_baseID = new int[(int)basicSoundTypes.Max];
            for (int sfxid = 0; sfxid < basicSFXEvents.Length; sfxid++)
            {
                basicSFXEvents[sfxid] = "";
                basicSFXEvents_baseID[sfxid] = -1;
            }
            List<string> SFXEvent_Attack_Hardpoint = new List<string>();
            List<string> SFXEvent_Attack_Hardpoint_Type = new List<string>();
            List<string> SFXEvent_Hardpoint_Destroyed = new List<string>();
            List<string> SFXEvent_Hardpoint_Destroyed_Type = new List<string>();
            List<int> SFXEvent_Attack_Hardpoint_BaseID = new List<int>();
            List<int> SFXEvent_Hardpoint_Destroyed_BaseID = new List<int>();

            System.Xml.XmlNode value = unit.SelectSingleNode("descendant::Tech_Level");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) techlevel = ReadIntFromString(value.InnerText);
            }
            value = unit.SelectSingleNode("descendant::Build_Initially_Locked");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    if (value.LastChild.Value.ToLower() == "yes") locked = 1; //May need to check "true" as well?
                    else locked = 0; //Distinguish explicitly unlocked vs undefined = unlocked for sufficiently complex variant chains
                }
            }
            value = unit.SelectSingleNode("descendant::Text_ID");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    username = value.InnerText.Trim();
                    if (!Text_Entry_Exists(username, entities)) entities.readerrors += "\nText " + username + " not found for " + name;
                }
            }
            value = unit.SelectSingleNode("descendant::Build_Cost_Credits");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) cost = ReadIntFromString(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Build_Time_Seconds");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) buildtime = ReadIntFromString(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Tactical_Build_Cost_Multiplayer");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    string trimmed = value.LastChild.Value.Trim();
                    if (trimmed != "") skirmcost = ReadIntFromString(value.LastChild.Value);
                }
            }
            value = unit.SelectSingleNode("descendant::Tactical_Build_Time_Seconds");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    string trimmed = value.LastChild.Value.Trim();
                    if (trimmed != "") skirmbuildtime = Single.Parse(value.LastChild.Value);
                }
            }
            value = unit.SelectSingleNode("descendant::Population_Value");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) pop = ReadIntFromString(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::AI_Combat_Power");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) cp = Single.Parse(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::EaWX_NoCalc");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    if (value.LastChild.Value.ToLower().Contains("yes")) nocalc = true;
                }
            }
            value = unit.SelectSingleNode("descendant::Maintenance_Cost");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) maintenance = Single.Parse(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Override_Bounty_SP");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) bounty = int.Parse(value.LastChild.Value);
            }
            XmlNodeList values = unit.SelectNodes("descendant::Company_Units");
            foreach (XmlNode val in values)
            {
                if (!(val is null))
                {
                    XmlNode comp = val.LastChild;
                    if (!(comp is null))
                    {
                        string[] units = ReadWhiteSpaceAsCommas(comp.Value);
                        if (percompany < 0) percompany = units.Length;
                        else percompany += units.Length;
                        foreach (string incompany in units)
                        {
                            if (incompany != "") companyunits.Add(incompany);
                        }
                    }
                }
            }
            values = unit.SelectNodes("descendant::Squadron_Units");
            foreach (XmlNode val in values)
            {
                if (!(val is null))
                {
                    XmlNode comp = val.LastChild;
                    if (!(comp is null))
                    {
                        string[] units = ReadWhiteSpaceAsCommas(comp.Value);
                        if (percompany < 0) percompany = units.Length;
                        else percompany += units.Length;
                        foreach (string incompany in units)
                        {
                            if (incompany != "") companyunits.Add(incompany);
                        }
                    }
                }
            }
            for (int tech = 0; tech <= 5; tech++)
            {
                values = unit.SelectNodes("descendant::Starting_Spawned_Units_Tech_" + tech.ToString());
                foreach (XmlNode val in values)
                {
                    if (!(val is null))
                    {
                        XmlNode spawn = val.LastChild;
                        if (!(spawn is null))
                        {
                            string[] data = ReadWhiteSpaceAsCommas(spawn.Value);
                            int qty = 0; 
                            if(data.Length > 1) qty = ReadIntFromString(data[1]);
                            garrison_entry gar = new garrison_entry
                            {
                                unitname = data[0],
                                parsingupfront = qty,
                                parsingreserve = 0,
                                parsingtech = tech,
                            };
                            garrison.Add(gar);
                        }
                    }
                }
                values = unit.SelectNodes("descendant::Reserve_Spawned_Units_Tech_" + tech.ToString());
                foreach (XmlNode val in values)
                {
                    if (!(val is null))
                    {
                        XmlNode spawn = val.LastChild;
                        if (!(spawn is null))
                        {
                            string[] data = ReadWhiteSpaceAsCommas(spawn.Value);
                            int qty = 0;
                            if (data.Length > 1) qty = ReadIntFromString(data[1]);
                            for (int i = 0; i < garrison.Count; i++)
                            {
                                garrison_entry gar = garrison[i];
                                if (gar.parsingtech == tech && gar.unitname == data[0])
                                {
                                    gar.parsingreserve = qty;
                                    garrison[i] = gar;
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::Land_Model_Name");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) model = value.LastChild.Value;
            }
            values = unit.SelectNodes("descendant::Land_Terrain_Model_Mapping");
            if (values.Count > 0)
            {
                foreach (XmlNode val in values)
                {
                    {
                        XmlNode comp = val.LastChild;
                        if (!(comp is null))
                        {
                            string[] maps = fullTrim(comp.Value).Split(',');
                            foreach (string map in maps) terrainMaps.Add(map);
                        }
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::Space_Model_Name");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) model = value.LastChild.Value;
            }
            value = unit.SelectSingleNode("descendant::Affiliation");
            if (!(value is null))
            {
                XmlNode aff = value.LastChild;
                if (!(aff is null))
                {
                    string[] split = fullTrim(aff.Value).Split(',');
                    foreach (string affil in split)
                    {
                        affiliations.Add(affil);
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::HardPoints");
            if (!(value is null))
            {
                Hardpoints = ReadWhiteSpaceAsCommas(value.InnerText);
            }
            else
            {
                value = unit.SelectSingleNode("descendant::Hardpoints");
                if (!(value is null))
                {
                    Hardpoints = ReadWhiteSpaceAsCommas(value.InnerText);
                }
            }
            /*if (name == "T4A_Company") //parse debug
            {
                bool visible = false;
            }*/
            value = unit.SelectSingleNode("descendant::Required_Special_Structures");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    reqstructures = value.InnerText;
                }
                else reqstructures = "";
            }
            value = unit.SelectSingleNode("descendant::Required_Orbiting_Units");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    reqorbit = value.InnerText;
                }
            }
            value = unit.SelectSingleNode("descendant::Shield_Armor_Type");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    shield_type = fullTrim(value.InnerText);
                }
            }
            value = unit.SelectSingleNode("descendant::Armor_Type");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    armor_type = fullTrim(value.InnerText);
                }
            }
            value = unit.SelectSingleNode("descendant::Encyclopedia_Unit_Class");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    unitclass = value.LastChild.Value;
                    string[] crewarray = unitclass.Split(' ');
                    string crewst = crewarray[crewarray.Length - 1];
                    int.TryParse(crewst.Replace(",", ""), out crew);
                    unitclass = unitclass.Trim();
                    if (crewarray.Length == 0) if (!Text_Entry_Exists(unitclass, entities)) entities.readerrors += "\nText " + unitclass + " not found for " + name;
                }
            }
            value = unit.SelectSingleNode("descendant::Required_Planets");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    planets = ReadWhiteSpaceAsCommas(value.InnerText);
                }
            }
            value = unit.SelectSingleNode("descendant::Encyclopedia_Text");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    tooltip = value.InnerText;
                    foreach (string entry in SplitXMLWhitespaceList(tooltip))
                    {
                        if (!Text_Entry_Exists(entry, entities)) entities.readerrors += "\nText " + entry + " not found for " + name;
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::Icon_Name");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    icon = value.LastChild.Value;
                }
            }
            value = unit.SelectSingleNode("descendant::Land_Bomber_Type");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    bombingRunUnit = value.LastChild.Value;
                }
            }
            if (bombingRunUnit == "")
            {
                value = unit.SelectSingleNode("descendant::Ship_Class");
                if (!(value is null))
                {
                    if (!(value.LastChild is null))
                    {
                        if (String.Equals(value.LastChild.Value, "bomber", StringComparison.OrdinalIgnoreCase))
                        {
                            entities.readerrors += "\nUnit " + name + " is categorized as a bomber but does not have a Land_Bomber_Type defined.";
                        }
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::Specific_Death_Anim_Type");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    deathAnim = value.LastChild.Value;
                }
            }
            value = unit.SelectSingleNode("descendant::Shield_Points");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    shield = ReadIntFromString(value.LastChild.Value);
                }
            }
            value = unit.SelectSingleNode("descendant::Shield_Refresh_Rate");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    regen = float.Parse(value.LastChild.Value);
                }
            }
            value = unit.SelectSingleNode("descendant::Tactical_Health");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    hp = ReadIntFromString(value.LastChild.Value);
                }
            }
            value = unit.SelectSingleNode("descendant::CategoryMask");
            if (!(value is null))
            {
                XmlNode mask = value.LastChild;
                if (!(mask is null))
                {
                    string[] split = fullTrim(mask.Value).Split('|');
                    foreach (string msk in split)
                    {
                        categories.Add(msk);
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::GUI_Row");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) gui_row = ReadIntFromString(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Build_Limit_Current_Per_Player");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) limit_concurrent = ReadIntFromString(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Build_Limit_Lifetime_Per_Player");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) limit_lifetime = ReadIntFromString(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Build_Max_Instances_Per_Planet");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) limit_planet = ReadIntFromString(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Max_Speed");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) speed = Single.Parse(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Min_Speed");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) min_speed = Single.Parse(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::OverrideAcceleration");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) accel = Single.Parse(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Max_Rate_Of_Turn");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) turn = Single.Parse(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::BTS");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) BTS = value.InnerText.Trim().Replace("\t", "");
            }
            value = unit.SelectSingleNode("descendant::Targeting_Max_Attack_Distance");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) range = Single.Parse(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Company_Transport_Unit");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    transport = value.LastChild.Value;
                }
            }
            value = unit.SelectSingleNode("descendant::Garrison_Category");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    garrison_type = value.LastChild.Value;
                }
            }
            value = unit.SelectSingleNode("descendant::Num_Garrison_Slots");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) garrison_slots = ReadIntFromString(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Garrison_Value");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) garrison_value = ReadIntFromString(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Type");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    locomotor_type = value.LastChild.Value;
                }
            }
            value = unit.SelectSingleNode("descendant::Is_Named_Hero");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    if (value.LastChild.Value.ToLower().Contains("yes")) hero = true;
                    namedhero = ParseAutoResolveBool(value.LastChild.Value);
                }
            }
            else
            {
                value = unit.SelectSingleNode("descendant::Is_Generic_Hero");
                if (!(value is null))
                {
                    if (!(value.LastChild is null))
                    {
                        if (value.LastChild.Value.ToLower().Contains("yes")) hero = true;
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::Is_Super_Weapon_Killer");
            if (!(value is null) && !(value.LastChild is null)) superweaponkiller = ParseAutoResolveBool(value.LastChild.Value);
            value = unit.SelectSingleNode("descendant::Unique_Space_Unit");
            if (!(value is null) && !(value.LastChild is null)) uniquespaceunit = value.LastChild.Value.Trim();
            value = unit.SelectSingleNode("descendant::Unique_Ground_Unit");
            if (!(value is null) && !(value.LastChild is null)) uniquegroundunit = value.LastChild.Value.Trim();
            value = unit.SelectSingleNode("descendant::Create_Team_Type");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    container = value.LastChild.Value.Trim();
                }
            }
            value = unit.SelectSingleNode("descendant::Property_Flags");
            if (!(value is null))
            {
                XmlNode mask = value.LastChild;
                if (!(mask is null))
                {
                    string[] split = fullTrim(mask.Value).Split('|');
                    foreach (string flg in split)
                    {
                        flags.Add(flg);
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::Behavior");
            if (!(value is null))
            {
                XmlNode mask = value.LastChild;
                if (!(mask is null))
                {
                    string[] split = fullTrim(mask.Value).Split(',');
                    foreach (string behave in split)
                    {
                        behaviors.Add(behave);
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::LandBehavior");
            if (!(value is null))
            {
                XmlNode mask = value.LastChild;
                if (!(mask is null))
                {
                    string[] split = fullTrim(mask.Value).Split(',');
                    foreach (string behave in split)
                    {
                        modebehaviors.Add(behave); //Shouldn't need space and land behaviors separately, unless heroes prove annoying in the future
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::SpaceBehavior");
            if (!(value is null))
            {
                XmlNode mask = value.LastChild;
                if (!(mask is null))
                {
                    string[] split = fullTrim(mask.Value).Split(',');
                    foreach (string behave in split)
                    {
                        modebehaviors.Add(behave);
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::Projectile_Types");
            if (!(value is null) && value.InnerText != "")
            {
                string proj = value.InnerText.Trim().ToLower();
                builtin.name = "biw";
                builtin.hpType = "BUILT-IN_WEAPON";
                builtin.hp = -1;
                builtin.targetable = false;
                builtin.quantity = 1;
                builtin.range = range;
                if (proj.Contains("_grenade"))
                {
                    builtin.range = 250; //Todo: read gravity tags properly instead of hardcoding
                }
                builtin.projectile = proj;
                builtin.firesound = "";
                builtin.diesound = "";
                builtin.inaccuracyAmounts = new List<float>();
                builtin.inaccuracyTypes = new List<string>();
                bool notfound = true;
                int index = LookupUntemplateID(proj);
                if (index < entities.projectilehashes.Count)
                {
                    for (int j = 0; j < entities.projectilehashes[index].Count; j++)
                    {
                        projectile project = entities.projectiles[entities.projectilehashes[index][j]];
                        if (project.name.ToLower() == proj)
                        {
                            builtin.damageType = project.damageType;
                            builtin.damageAmount = project.damageAmount;
                            builtin.blastRadius = project.blastRadius;
                            notfound = false;
                            break;
                        }
                    }
                }
                if (notfound && proj != "") entities.readerrors += "\nCannot find projectile type " + value.InnerText.Trim() + " for unit " + name;
                value = unit.SelectSingleNode("descendant::Projectile_Fire_Recharge_Seconds");
                if (!(value is null))
                {
                    if (!(value.LastChild is null)) builtin.recharge = Single.Parse(value.LastChild.Value);
                }
                value = unit.SelectSingleNode("descendant::Projectile_Fire_Pulse_Count");
                if (!(value is null))
                {
                    if (!(value.LastChild is null)) builtin.pulseCount = Single.Parse(value.LastChild.Value);
                }
                else builtin.pulseCount = 1;
                value = unit.SelectSingleNode("descendant::Projectile_Fire_Pulse_Delay_Seconds");
                if (!(value is null))
                {
                    if (!(value.LastChild is null)) builtin.pulseDelay = Single.Parse(value.LastChild.Value);
                }
                value = unit.SelectSingleNode("descendant::Fire_Category_Restrictions");
                if (!(value is null))
                {
                    XmlNode res = value.LastChild;
                    if (!(res is null))
                    {
                        string[] split = fullTrim(res.Value).Split(',');
                        foreach (string restrict in split)
                        {
                            builtin.inaccuracyTypes.Add(restrict);
                            builtin.inaccuracyAmounts.Add(100);
                        }
                    }
                }
                value = unit.SelectSingleNode("descendant::SFXEvent_Fire");
                if (!(value is null)) builtin.firesound = value.InnerText.Trim();
                XmlNodeList inaccs = unit.SelectNodes("descendant::Targeting_Fire_Inaccuracy");
                foreach (XmlNode inacc in inaccs)
                {
                    if (!(inacc is null))
                    {
                        if (!(inacc.LastChild is null))
                        {
                            string[] vals = fullTrim(inacc.LastChild.Value).Split(',');
                            if (vals.Length > 1)
                            {
                                builtin.inaccuracyTypes.Add(vals[0]);
                                builtin.inaccuracyAmounts.Add(float.Parse(vals[1]));
                            }
                        }
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::Hyperspace_Speed");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) hyperspaceSpeed = float.Parse(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::Hyperspace");
            if (!(value is null))
            {
                if (String.Equals(value.LastChild.Value, "no", StringComparison.OrdinalIgnoreCase)) hyperspaceSpeed = 0; //Probably more useful to mark this rather than store the useless value
            }
            value = unit.SelectSingleNode("descendant::Highlight_Blob_Material_Name");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    highlight = value.LastChild.Value;
                }
            }
            value = unit.SelectSingleNode("descendant::EaWX_Crew_Efficiency");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) crew_efficiency = Single.Parse(value.LastChild.Value);
            }
            value = unit.SelectSingleNode("descendant::EaWX_Length");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) length = int.Parse(value.LastChild.Value);
            }
            //TODO read Destruction_Survivors on EX-F and get the self destruct ability linked there
            value = unit.SelectSingleNode("descendant::Death_Explosions");
            if (!(value is null) && value.InnerText != "")
            {
                string proj = value.InnerText.Trim().ToLower();
                //bool notfound = true;
                int index = LookupUntemplateID(proj);
                if (index < entities.projectilehashes.Count)
                {
                    for (int j = 0; j < entities.projectilehashes[index].Count; j++)
                    {
                        projectile project = entities.projectiles[entities.projectilehashes[index][j]];
                        if (project.name.ToLower() == proj)
                        {
                            builtin.name = "dest";
                            builtin.hpType = "DESTRUCTION";
                            builtin.hp = -1;
                            builtin.targetable = false;
                            builtin.quantity = 1;
                            builtin.range = range;
                            builtin.projectile = proj;
                            builtin.firesound = "";
                            builtin.diesound = "";
                            builtin.inaccuracyAmounts = new List<float>();
                            builtin.inaccuracyTypes = new List<string>();
                            builtin.recharge = 1;
                            builtin.pulseCount = 1;
                            builtin.pulseDelay = 0;

                            builtin.damageType = project.damageType;
                            builtin.damageAmount = project.damageAmount;
                            builtin.blastRadius = project.blastRadius;
                            //notfound = false;
                            break;
                        }
                    }
                }
                //if (notfound && proj != "") entities.readerrors += "\nCannot find death explosion type " + value.InnerText.Trim() + " for unit " + name; //Comes up way too often while reading normal particles and is skipped for optimizations
            }
            value = unit.SelectSingleNode("descendant::Unit_Abilities_Data");
            if (!(value is null))
            {
                XmlNodeList abilityNodes = value.SelectNodes("descendant::Unit_Ability");
                foreach (XmlNode able in abilityNodes)
                {
                    unitability forlist = new unitability();
                    forlist.icon = "";
                    forlist.username = "";
                    forlist.ability = "";
                    forlist.desc = "";
                    forlist.sound = "";
                    forlist.linkedEntity = "";
                    forlist.damageMod = 1;
                    forlist.defenseMod = 1;
                    forlist.reloadMod = 1;
                    forlist.shieldMod = 1;
                    forlist.speedMod = 1;

                    if (!(able is null))
                    {
                        XmlNode abdata = able.SelectSingleNode("descendant::Type");
                        if (!(abdata is null))
                        {
                            if (!(abdata.LastChild is null)) forlist.type = abdata.LastChild.Value;
                            abdata = able.SelectSingleNode("descendant::Alternate_Name_Text");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.username = abdata.LastChild.Value;
                            else
                            {//These seem to be consistent, unlike icon names
                                forlist.username = "TEXT_TOOLTIP_ABILITY_" + forlist.type.ToUpper() + "_NAME";
                            }
                            forlist.username = Find_Text_Entry(forlist.username, entities);
                            abdata = able.SelectSingleNode("descendant::Alternate_Description_Text");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.desc = abdata.LastChild.Value;
                            else
                            {
                                forlist.desc = "TEXT_TOOLTIP_ABILITY_" + forlist.type.ToUpper() + "_DESCRIPTION";
                            }
                            abdata = able.SelectSingleNode("descendant::GUI_Activated_Ability_Name");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.ability = abdata.LastChild.Value.Trim();
                            abdata = able.SelectSingleNode("descendant::Recharge_Seconds");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.recharge = Single.Parse(abdata.LastChild.Value.Replace("f", "").Replace("F", ""));
                            abdata = able.SelectSingleNode("descendant::Expiration_Seconds");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.expiration = Single.Parse(abdata.LastChild.Value.Replace("f", "").Replace("F", ""));
                            abdata = able.SelectSingleNode("descendant::Effective_Radius");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.radius = Single.Parse(abdata.LastChild.Value.Replace("f", "").Replace("F", ""));
                            abdata = able.SelectSingleNode("descendant::Damage_Percent_When_Activated");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.selfdamage = Single.Parse(abdata.LastChild.Value.Replace("f", "").Replace("F", ""));
                            abdata = able.SelectSingleNode("descendant::SFXEvent_Target_Ability");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.sound = abdata.InnerText.Trim();
                            if (forlist.sound == "") //Todo check if these are all the sound fields and if they can ever exist simultaneously
                            {
                                abdata = able.SelectSingleNode("descendant::SFXEvent_GUI_Unit_Ability_Activated");
                                if (!(abdata is null) && !(abdata.LastChild is null)) forlist.sound = abdata.InnerText.Trim();
                            }
                            abdata = able.SelectSingleNode("descendant::SFXEvent_GUI_Unit_Ability_Deactivated");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.deactivatesound = abdata.InnerText.Trim();
                            XmlNodeList mods = able.SelectNodes("descendant::Mod_Multiplier");
                            foreach (XmlNode mod in mods)
                            {
                                if (!(mod is null))
                                {
                                    if (!(mod.LastChild is null))
                                    {
                                        string[] vals = fullTrim(mod.LastChild.Value).Split(',');
                                        if (vals.Length > 1)
                                        {
                                            float mult = float.Parse(vals[1].Replace("f", "").Replace("F", ""));
                                            switch (vals[0])
                                            {
                                                case "WEAPON_DELAY_MULTIPLIER":
                                                    forlist.reloadMod *= mult;
                                                    break;
                                                case "FIRE_RATE_MULTIPLIER":
                                                    forlist.reloadMod /= mult;
                                                    break;
                                                case "SHIELD_REGEN_MULTIPLIER":
                                                    forlist.shieldMod = mult;
                                                    break;
                                                case "SHIELD_REGEN_INTERVAL_MULTIPLIER": //Technically this is not what it does, but the end math is the same
                                                    forlist.shieldMod /= mult;
                                                    break;
                                                case "TAKE_DAMAGE_MULTIPLIER":
                                                    forlist.defenseMod = mult;
                                                    break;
                                                case "CAUSE_DAMAGE_MULTIPLIER":
                                                    forlist.damageMod = mult;
                                                    break;
                                                case "SPEED_MULTIPLIER":
                                                    forlist.speedMod = mult;
                                                    break;
                                            }
                                        }
                                    }
                                }
                            }
                            abdata = able.SelectSingleNode("descendant::Particle_Effect");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.linkedEntity = abdata.InnerText.Trim();
                            abdata = able.SelectSingleNode("descendant::Spawned_Object_Type");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.linkedEntity = abdata.InnerText.Trim();

                            abdata = able.SelectSingleNode("descendant::Alternate_Icon_Name");
                            if (!(abdata is null) && !(abdata.LastChild is null)) forlist.icon = abdata.LastChild.Value;
                            else
                            {
                                switch (forlist.type.ToUpper())
                                { //Could do a default block for the nontrivial number that are simply I_SA_ namehere .tga, but this is already set up
                                    case "AREA_EFFECT_CONVERT":
                                        forlist.icon = "I_SA_JOIN_ME.TGA";
                                        break;
                                    case "AREA_EFFECT_HEAL":
                                        forlist.icon = "I_SA_AREA_HEAL.TGA";
                                        break;
                                    case "AREA_EFFECT_STUN":
                                        forlist.icon = "I_SA_ELECTRONIC_SCRAMBLE.TGA";
                                        break;
                                    case "BARRAGE":
                                        forlist.icon = "I_SA_BARRAGE_AREA.TGA";
                                        break;
                                    case "BERSERKER":
                                        forlist.icon = "I_SA_BERSERKER.TGA";
                                        break;
                                    case "BLAST":
                                        forlist.icon = "I_SA_BLAST.TGA";
                                        break;
                                    case "BUZZ_DROIDS":
                                        forlist.icon = "I_SA_BUZZ_DROIDS.TGA";
                                        break;
                                    case "CABLE_ATTACK":
                                        forlist.icon = "I_SA_TOW_CABLE_ATTACK.TGA";
                                        break;
                                    case "CAPTURE_VEHICLE":
                                        forlist.icon = "I_SA_CAPTURE_VEHICLES.TGA";
                                        break;
                                    case "CLUSTER_BOMB":
                                        forlist.icon = "I_SA_CLUSTER_BOMB.TGA";
                                        break;
                                    case "CONCENTRATE_FIRE":
                                        forlist.icon = "I_SA_ALL_SHIPS_CONCENTRATE_FIRE.TGA";
                                        break;
                                    case "CORRUPT_SYSTEMS":
                                        forlist.icon = "I_SA_CORRUPT_SYSTEMS.TGA";
                                        break;
                                    case "DEFEND":
                                        forlist.icon = "I_SA_DEFEND_MODE.TGA";
                                        break;
                                    case "DEPLOY":
                                        forlist.icon = "I_SA_DEPLOY.TGA"; //TODO figure out when to use I_SA_DEPLOY_SQUAD.TGA
                                        break;//Randomly switch to I_SA_UNDEPLOY.TGA for the easter egg?
                                    case "DEPLOY_TROOPERS":
                                        forlist.icon = "I_SA_DEPLOY_STORMTROOPERS.TGA";
                                        break;
                                    case "DETONATE_REMOTE_BOMB":
                                        forlist.icon = "I_SA_DETONATE_REMOTE_BOMB.TGA";
                                        break;
                                    case "DRAIN_LIFE":
                                        forlist.icon = "I_SA_DRAIN_LIFE.TGA";
                                        break;
                                    case "EJECT_VEHICLE_THIEF":
                                        forlist.icon = "I_SA_CAPTURE_VEHICLES.TGA"; //Not entirely sure if this is right
                                        break;
                                    case "ENERGY_WEAPON":
                                        forlist.icon = "I_SA_FIRE_ENERGY_WEAPON.TGA";
                                        break;
                                    case "FIRE_LOBBING_SUPERWEAPON":
                                        forlist.icon = "";
                                        break;
                                    case "FLAME_THROWER":
                                        forlist.icon = "I_SA_FLAME_THROWER.TGA";
                                        break;
                                    case "FORCE_CLOAK":
                                        forlist.icon = "I_SA_FORCE_CLOAK.TGA";
                                        break;
                                    case "FORCE_CONFUSE":
                                        forlist.icon = "I_SA_FORCE_CONFUSE.TGA";
                                        break;
                                    case "FORCE_LIGHTNING":
                                        forlist.icon = "I_SA_FORCE_LIGHTING.TGA";
                                        break;
                                    case "FORCE_SIGHT":
                                        forlist.icon = "I_SA_FORCE_SIGHT.TGA";
                                        break;
                                    case "FORCE_TELEKINESIS":
                                        forlist.icon = "I_SA_FORCE_CRUSH.TGA";
                                        break;
                                    case "FORCE_WHIRLWIND":
                                        forlist.icon = "I_SA_FORCE_PUSH.TGA";
                                        break;
                                    case "FOW_REVEAL_PING":
                                        forlist.icon = "I_SA_SENSOR_PING.TGA";
                                        break;
                                    case "FULL_SALVO":
                                        forlist.icon = "I_SA_FULL_SALVO.TGA";
                                        break;
                                    case "HARMONIC_BOMB":
                                        forlist.icon = "I_SA_HARMONIC_BOMB.TGA";
                                        break;
                                    case "HUNT":
                                        forlist.icon = "I_SA_HUNT.TGA";
                                        break;
                                    case "INFECTION":
                                        forlist.icon = "I_SA_INFECTION.TGA";
                                        break;
                                    case "INTERDICT":
                                        forlist.icon = "I_SA_INTERDICT.TGA";
                                        break;
                                    case "INVULNERABILITY":
                                        forlist.icon = "I_SA_EVASIVE_MANEUVERS.TGA";
                                        break;
                                    case "ION_CANNON_SHOT":
                                        forlist.icon = "I_SA_ION_CANNON_SHOT.TGA";
                                        break;
                                    case "JET_PACK":
                                        forlist.icon = "I_SA_JETPACK_JUMP.TGA";
                                        break;
                                    case "LASER_DEFENSE":
                                        forlist.icon = "I_SA_LASER_DEFENSE.TGA";
                                        break;
                                    case "LEECH_SHIELDS":
                                        forlist.icon = "I_SA_LEECH_SHIELDS.TGA";
                                        break;
                                    case "LUCKY_SHOT":
                                        forlist.icon = "I_SA_LUCKY_SHOT.TGA";
                                        break;
                                    case "LURE":
                                        forlist.icon = "I_SA_LURE.TGA";
                                        break;
                                    case "MAXIMUM_FIREPOWER":
                                        forlist.icon = "I_SA_MAXIMUM_FIREPOWER.TGA";
                                        break;
                                    case "MISSILE_SHIELD":
                                        forlist.icon = "I_SA_MISSILE_JAMMER.TGA"; //todo sort out I_SA_MISSILE_JAMMING.TGA
                                        break;
                                    case "PLACE_REMOTE_BOMB":
                                        forlist.icon = "I_SA_STICKY_BOMB.TGA";
                                        break;
                                    case "POWER_TO_WEAPONS":
                                        forlist.icon = "I_SA_POWER_TO_WEAPONS.TGA";
                                        break;
                                    case "PROXIMITY_MINES":
                                        forlist.icon = "I_SA_PROXIMITY_MINES.TGA";
                                        break;
                                    case "RADIOACTIVE_CONTAMINATE":
                                        forlist.icon = "I_SA_CONTAMINATE.TGA";
                                        break;
                                    case "REPLENISH_WINGMEN":
                                        forlist.icon = "I_SA_COVER_ME.TGA";
                                        break;
                                    case "ROCKET_ATTACK":
                                        forlist.icon = "I_SA_ROCKET_ATTACK.TGA";
                                        break;
                                    case "SELF_DESTRUCT":
                                        forlist.icon = "I_SA_SELF_DESTRUCT.TGA";
                                        break;
                                    case "SABER_THROW":
                                        forlist.icon = "I_SA_SABER_THROW.TGA";
                                        break;
                                    case "SENSOR_JAMMING":
                                        forlist.icon = "I_SA_SENSOR_JAMMING.TGA";
                                        break;
                                    case "SHIELD_FLARE":
                                        forlist.icon = "I_SA_SHIELD_FLARE.TGA";
                                        break;
                                    case "SPOILER_LOCK":
                                        forlist.icon = "I_SA_S_FOIL_MODE.TGA";
                                        break;
                                    case "SPREAD_OUT":
                                        forlist.icon = "I_SA_SPREAD_OUT.TGA";
                                        break;
                                    case "SPRINT":
                                        forlist.icon = "I_SA_SPRINT.TGA";
                                        break;
                                    case "STICKY_BOMB":
                                        forlist.icon = "I_SA_STICKY_BOMB.TGA";
                                        break;
                                    case "STIM_PACK":
                                        forlist.icon = "I_SA_STIM_PACK.TGA";
                                        break;
                                    case "STEALTH":
                                        forlist.icon = "I_SA_STEALTH.TGA";
                                        break;
                                    case "STUN":
                                        forlist.icon = "I_SA_STUN.TGA";
                                        break;
                                    case "SUPER_LASER":
                                        forlist.icon = "I_SA_FIRE_ENERGY_WEAPON.TGA";
                                        break;
                                    case "SUMMON":
                                        forlist.icon = "I_SA_SUMMON.TGA";
                                        break;
                                    case "SWAP_WEAPONS":
                                        forlist.icon = "I_SA_FORCE_CLOAK.TGA";
                                        break;
                                    case "TARGETED_HACK":
                                        forlist.icon = "I_SA_HACK_TURRET.TGA";
                                        break;
                                    case "TACTICAL_BRIBE":
                                        forlist.icon = "I_SA_TACTICAL_BRIBE.TGA";
                                        break;
                                    case "TARGETED_INVULNERABILITY":
                                        forlist.icon = "I_SA_FORCE_PROTECT.TGA";
                                        break;
                                    case "TARGETED_REPAIR":
                                        forlist.icon = "I_SA_REPAIR_VEHICLE.TGA";
                                        break;
                                    case "TRACTOR_BEAM":
                                        forlist.icon = "I_SA_TRACTOR_BEAM.TGA";
                                        break;
                                    case "TURBO":
                                        forlist.icon = "I_SA_POWER_TO_ENGINES.TGA";
                                        break;
                                    case "UNTARGETED_STICKY_BOMB":
                                        forlist.icon = "I_SA_DROP_BOMB.TGA";
                                        break;
                                    case "WEAKEN_ENEMY":
                                        forlist.icon = "I_SA_WEAKEN_ENEMY.TGA";
                                        break;
                                }
                            }
                            unitabilities.Add(forlist);
                        }
                        //else <Unit_Abilities_Data SubObjectList="No"> < Unit_Ability /> does not in fact block inheritance of unit abilities. It might work for regular abilities though?
                    }
                }
            }
            value = unit.SelectSingleNode("descendant::Abilities");
            if (!(value is null))
            {
                XmlNodeList abilityNodes = value.SelectNodes("*");
                foreach (XmlNode able in abilityNodes)
                {
                    ability forlist = new ability
                    {
                        activation = "",
                        applicable_types = new string[0],
                        applicable_categories = new string[0],
                        excluded_types = new string[0],
                        linkedEntity = "",
                        sound = "",
                        recharge = -1,
                        radius = -1,
                        minradius = -1,
                        maxradius = -1,
                        duration = -1,
                        genericBool = false,
                        genericValue = -1,
                        stacking = -1,

                        damageBonus = 0, //Use the value of having no effect rather than a flag for invalid
                        defenseBonus = 0,
                        shieldBonus = 0,
                        healthBonus = 0,
                        speedBonus = 0,

                        percentCredits = 0,
                        absoluteCredits = 0,
                        priceReduction = 0,
                        timeReduction = 0,
                    };
                    forlist.type = able.Name;
                    if (able.Attributes is null || able.Attributes.Count == 0)
                    {
                        entities.readerrors += "\nUnexpected ability " + able.Name + " on unit " + name;
                        continue;
                    }
                    forlist.name = able.Attributes[0].Value;

                    //Widely used generic tags
                    XmlNode abdata = able.SelectSingleNode("descendant::Activation_Style");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.activation = abdata.LastChild.Value.Trim();
                    abdata = able.SelectSingleNode("descendant::Applicable_Unit_Types");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.applicable_types = ReadWhiteSpaceAsCommas(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Excluded_Unit_Types");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.excluded_types = ReadWhiteSpaceAsCommas(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Applicable_Unit_Categories");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.applicable_categories = ReadWhiteSpaceAsCommas(abdata.LastChild.Value.Replace("|", ""));
                    abdata = able.SelectSingleNode("descendant::Activation_Min_Range");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.minradius = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Activation_Max_Range");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.maxradius = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Spawned_Object_Type");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.linkedEntity = abdata.LastChild.Value.Trim();

                    abdata = able.SelectSingleNode("descendant::SFXEvent_Target_Affected");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.sound = abdata.InnerText.Trim();
                    if (forlist.sound == "") //Todo check if these are all the sound fields and if they can ever exist simultaneously
                    {
                        abdata = able.SelectSingleNode("descendant::SFXEvent_Activate");
                        if (!(abdata is null) && !(abdata.LastChild is null)) forlist.sound = abdata.InnerText.Trim();
                    }
                    if (forlist.sound == "") //Todo check if these are all the sound fields and if they can ever exist simultaneously
                    {
                        abdata = able.SelectSingleNode("descendant::Activate_SFX");
                        if (!(abdata is null) && !(abdata.LastChild is null)) forlist.sound = abdata.InnerText.Trim();
                    }

                    abdata = able.SelectSingleNode("descendant::Mine_Type");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.linkedEntity = abdata.LastChild.Value.Trim();

                    //command bonus
                    abdata = able.SelectSingleNode("descendant::Damage_Bonus_Percentage");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.damageBonus = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Health_Bonus_Percentage");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.healthBonus = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Shield_Bonus_Percentage");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.shieldBonus = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Defense_Bonus_Percentage");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.defenseBonus = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Movement_Speed_Bonus_Percentage");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.speedBonus = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Stacking_Category");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.stacking = ReadIntFromString(abdata.LastChild.Value);

                    abdata = able.SelectSingleNode("descendant::FOW_Reveal_Range_Multiplier");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.genericValue = Single.Parse(abdata.LastChild.Value);

                    //admin
                    abdata = able.SelectSingleNode("descendant::Price_Reduction_Percentage");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.priceReduction = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Time_Reduction_Percentage");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.timeReduction = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Percentage_Income_Modifier");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.percentCredits = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Absolute_Income_Modifier");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.absoluteCredits = Single.Parse(abdata.LastChild.Value);

                    //Point defense
                    abdata = able.SelectSingleNode("descendant::Projectile_Types_Targeted");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.applicable_types = ReadWhiteSpaceAsCommas(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Recharge_Time_In_Secs");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.recharge = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Protection_Radius");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.radius = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Defense_Duration_In_Secs");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.duration = Single.Parse(abdata.LastChild.Value);

                    //Heal
                    abdata = able.SelectSingleNode("descendant::Heal_Amount");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.genericValue = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Heal_Percent");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.duration = Single.Parse(abdata.LastChild.Value); //Might want another variable for this
                    abdata = able.SelectSingleNode("descendant::Heal_Range");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.radius = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Heal_Interval_In_Secs");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.recharge = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Single_Target_Heal");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.genericBool = !abdata.LastChild.Value.ToLower().Contains("yes");

                    //Stun
                    abdata = able.SelectSingleNode("descendant::Stun_Range");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.radius = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Stunned_Particle_Effect");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.linkedEntity = abdata.LastChild.Value.Trim();
                    abdata = able.SelectSingleNode("descendant::Stun_Time_In_Secs");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.duration = Single.Parse(abdata.LastChild.Value);

                    //Grenade
                    abdata = able.SelectSingleNode("descendant::Grenade_Type");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.linkedEntity = abdata.LastChild.Value.Trim();
                    abdata = able.SelectSingleNode("descendant::Grenade_Explode_Timer_In_Secs");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.duration = Single.Parse(abdata.LastChild.Value);

                    abdata = able.SelectSingleNode("descendant::Bomb_Countdown_Seconds");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.duration = Single.Parse(abdata.LastChild.Value);

                    //Reflect/block
                    abdata = able.SelectSingleNode("descendant::Redirect_Chance");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.genericValue = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Block_Chance");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.healthBonus = Single.Parse(abdata.LastChild.Value);

                    //Absorb
                    abdata = able.SelectSingleNode("descendant::Absorb_Chance");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.genericValue = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Damage_Absorb_Percentage");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.healthBonus = Single.Parse(abdata.LastChild.Value);
                    abdata = able.SelectSingleNode("descendant::Damage_Absorb_Amount");
                    if (!(abdata is null) && !(abdata.LastChild is null)) forlist.duration = Single.Parse(abdata.LastChild.Value);


                    switch (forlist.type)
                    {
                        case "Laser_Defense_Ability": //todo, save PD stats to fields in main unit?
                            break;
                            //todo be able to add command bonuses to global list for any number of heroes on the field
                            /*
                             * todo interdiction mines documentation. It's just fighter spawn data, right?
                                Repair fighters needs numbers
                                Battle mediation and suchlike
                            UNTARGETED_STICKY_BOMB is entirely a unita bility, not an ability
                             */
                    }

                    abilities.Add(forlist);
                }
            }
            value = unit.SelectSingleNode("descendant::SFXEvent_Build_Started");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Build_Started] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Build_Cancelled");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Build_Cancelled] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Build_Complete");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Build_Complete] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Bombard_Select_Target");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Bombard_Select_Target] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Bombard_Incoming");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Bombard_Incoming] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Tactical_Build_Started");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Tactical_Build_Started] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Tactical_Build_Complete");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Tactical_Build_Complete] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Tactical_Build_Cancelled");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Tactical_Build_Cancelled] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Select");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Select] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Move");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Move] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Fleet_Move");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Fleet_Move] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Attack");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Attack] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Guard");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Assist_Move] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Assist_Move");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Guard] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Assist_Attack");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Assist_Attack] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Health_Low_Warning");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Health_Low_Warning] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Health_Critical_Warning");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Health_Critical_Warning] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Move_Into_Nebula");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Move_Into_Nebula] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Move_Into_Asteroid_Field");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Move_Into_Asteroid_Field] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Engine_Idle_Loop");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Engine_Idle_Loop] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Engine_Moving_Loop");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Engine_Moving_Loop] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Engine_Cinematic_Focus_Loop");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Engine_Cinematic_Focus_Loop] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Damaged_By_Asteroid");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Damaged_By_Asteroid] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Turret_Rotating_Loop");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Turret_Rotating_Loop] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::Death_SFXEvent_Start_Die");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.Death_SFXEvent_Start_Die] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::SFXEvent_Ambient_Moving");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.SFXEvent_Ambient_Moving] = value.InnerText.Trim();
            value = unit.SelectSingleNode("descendant::Spin_Away_On_Death_SFXEvent_Start_Die");
            if (!(value is null)) basicSFXEvents[(int)basicSoundTypes.Spin_Away_On_Death_SFXEvent_Start_Die] = value.InnerText.Trim();
            values = unit.SelectNodes("descendant::SFXEvent_Attack_Hardpoint");
            if (values.Count > 0)
            {
                foreach (XmlNode effect in values)
                {
                    {
                        if (!(effect.LastChild is null))
                        {
                            string[] types = ReadWhiteSpaceAsCommas(effect.InnerText);
                            if (types.Length > 1)
                            {
                                if (!SFXEvent_Attack_Hardpoint_Type.Contains(types[0]))
                                {
                                    SFXEvent_Attack_Hardpoint.Add(types[1]);
                                    SFXEvent_Attack_Hardpoint_Type.Add(types[0]);
                                    SFXEvent_Attack_Hardpoint_BaseID.Add(-1);
                                }
                            }
                        }
                    }
                }
            }
            values = unit.SelectNodes("descendant::SFXEvent_Hardpoint_Destroyed");
            if (values.Count > 0)
            {
                foreach (XmlNode effect in values)
                {
                    {
                        if (!(effect.LastChild is null))
                        {
                            string[] types = ReadWhiteSpaceAsCommas(effect.InnerText);
                            if (types.Length > 1)
                            {
                                if (!SFXEvent_Hardpoint_Destroyed_Type.Contains(types[0]))
                                {
                                    SFXEvent_Hardpoint_Destroyed.Add(types[1]);
                                    SFXEvent_Hardpoint_Destroyed_Type.Add(types[0]);
                                    SFXEvent_Hardpoint_Destroyed_BaseID.Add(-1);
                                }
                            }
                        }
                    }
                }
            }

            value = unit.SelectSingleNode("descendant::Variant_Of_Existing_Type");
            if (!(value is null))
            {
                if (!(value.LastChild is null)) variant = fullTrim(value.LastChild.Value);
            }
            //else
            //{//This happens on gunships and I'll need to filter those out before it can be useful
            //needsvariant = needsvariant; //MessageBox.Show(name + " is missing data and variant of. Panic!");
            //}

            unit unidad = new unit
            {
                variantof = variant,
                variantbase = variant, //Stores the high level variantof, unlike the top field which is erased in the detemplating process
                unitname = name,
                username = username,
                elementName = unit.LocalName,
                icon = icon,
                bombingRunUnit = bombingRunUnit,
                deathAnim = deathAnim,
                cost = cost,
                buildtime = buildtime,
                skirmcost = skirmcost,
                skirmbuildtime = skirmbuildtime,
                affiliations = affiliations,
                fake_affiliations = new List<string>(),
                pop = pop,
                techlevel = techlevel,
                locked = locked,
                reqstructures = reqstructures,
                reqorbit = reqorbit,
                cp = cp,
                maintenance = maintenance,
                bounty = bounty,
                percompany = percompany,
                companyunits = companyunits,
                datafile = file,
                reqfile = file,
                reqtemplate = name,
                shield_type = shield_type,
                armor_type = armor_type,
                unitclass = unitclass,
                planets = planets,
                tooltip = tooltip,
                crew = crew,
                shield = shield,
                regen = regen,
                hp = hp,
                gui_row = gui_row,
                limit_concurrent = limit_concurrent,
                limit_lifetime = limit_lifetime,
                limit_planet = limit_planet,
                speed = speed,
                min_speed = min_speed,
                accel = accel,
                turn = turn,
                range = range,
                categories = categories,
                Hardpoints = Hardpoints,
                model = model,
                terrainMaps = terrainMaps,
                variantchain = new List<string>(),
                BTS = BTS,
                transport = transport,
                garrison_slots = garrison_slots,
                garrison_value = garrison_value,
                garrison_type = garrison_type,
                flags = flags,
                modebehaviors = modebehaviors,
                behaviors = behaviors,
                locomotor_type = locomotor_type,
                container = container,
                cost_baseID = -1,
                pop_baseID = -1,
                crew_baseID = -1,
                buildtime_baseID = -1,
                skirmcost_baseID = -1,
                skirmbuildtime_baseID = -1,
                atype_baseID = -1,
                stype_baseID = -1,
                hp_baseID = -1,
                shield_baseID = -1,
                regen_baseID = -1,
                gui_row_baseID = -1,
                concurrent_baseID = -1,
                lifetime_baseID = -1,
                planetlimit_baseID = -1,
                speed_baseID = -1,
                min_speed_baseID = -1,
                accel_baseID = -1,
                turn_baseID = -1,
                range_baseID = -1,
                lomotor_baseID = -1,
                garrisonSlots_baseID = -1,
                garrisonValue_baseID = -1,
                garrisonType_baseID = -1,
                maintenance_baseID = -1,
                ability_baseID = -1,
                unitability_baseID = -1,
                hyperspaceSpeed_baseID = -1,
                highlight_baseID = -1,
                length_baseID = -1,
                efficiency_baseID = -1,
                cp_baseID = -1,
                bounty_baseID = -1,
                abilities = abilities,
                unitabilities = unitabilities,
                hero = hero,
                namedhero = namedhero,
                superweaponkiller = superweaponkiller,
                uniquespaceunit = uniquespaceunit,
                uniquegroundunit = uniquegroundunit,
                builtin = builtin,
                garrison = garrison,
                hyperspaceSpeed = hyperspaceSpeed,
                highlight = highlight,
                length = length,
                crew_efficiency = crew_efficiency,
                nocalc = nocalc,
                garrison_lua = new List<garrison_lua>(),
                BasicSFXEvents = basicSFXEvents,
                BasicSFXEvents_baseID = basicSFXEvents_baseID,
                SFXEvent_Attack_Hardpoint = SFXEvent_Attack_Hardpoint,
                SFXEvent_Attack_Hardpoint_Type = SFXEvent_Attack_Hardpoint_Type,
                SFXEvent_Attack_Hardpoint_BaseID = SFXEvent_Attack_Hardpoint_BaseID,
                SFXEvent_Hardpoint_Destroyed = SFXEvent_Hardpoint_Destroyed,
                SFXEvent_Hardpoint_Destroyed_Type = SFXEvent_Hardpoint_Destroyed_Type,
                SFXEvent_Hardpoint_Destroyed_BaseID = SFXEvent_Hardpoint_Destroyed_BaseID,
            };

            entities.objects.Add(unidad);

            /*if (type == 1)
            {
                entities.groundCompanies.Add(unidad);
            }
            else if (type == 2)
            {
                entities.groundUnits.Add(unidad);
            }
            else if (type == 3)
            {
                entities.spaceHeroes.Add(unidad);
            }
            else if (type == 4)
            {
                entities.heroCompanies.Add(unidad);
            }
            else if (type == 5)
            {
                entities.groundHeroes.Add(unidad);
            }
            else if (type == 6)
            {
                entities.structures.Add(unidad);
            }
            /*else if (type == 7)
            {
                globals.groundInfantry.Add(unidad);
            }
            else if (type == 8)
            {
                globals.squadrons.Add(unidad);
            }
            else if (type == 9)
            {
                globals.upgrades.Add(unidad);
            }*/
            /*else
            {
                entities.spaceUnits.Add(unidad);
            }*/
        }
        catch (Exception e)
        {
            MessageBox.Show("Error parsing unit " + name +  " in file " + file + "\n" + e.Message + "\n\nParsing will continue, but data will be missing");
        }

        return false;
    }

    public static float getHealScore(ability able)
    {
        float corenne = able.genericValue / able.recharge;
        if (able.applicable_categories.Contains("Fighter")) corenne *= 12;
        else if (able.genericBool) corenne *= 20;
        return corenne;
    }

    public static float getDefenseMod(unit unit)
    {
        float corenne = 1; //Multiplicative identity, not additive
        
        foreach (ability able in unit.abilities)
        {
            switch (able.type)
            {
                case "Redirect_Blaster_Ability":
                    bool inf = able.applicable_categories.Contains("Infantry"); //Don't count Jedi skills
                    if (!inf || inf && able.applicable_categories.Contains("Vehicle"))
                    {
                        corenne += able.genericValue + able.healthBonus;
                    }
                    break;
                case "Absorb_Blaster_Ability":
                    bool inf2 = able.applicable_categories.Contains("Infantry");
                    if (!inf2 || inf2 && able.applicable_categories.Contains("Vehicle"))
                    {
                        corenne += able.genericValue;
                    }
                    break;
            }
        }

        return corenne;
    }

    public static void parseObjectFile(string objectfile, entities entities)
    {
        string path = getModFile(objectfile, entities);
        if (path == "") path = "*" + objectfile;

        try
        {
            XmlDocument doc = readModXmlOrMeg(objectfile, entities);
            XmlNode root = doc.DocumentElement;
            if (root is null) return;

            XmlNodeList objects = root.SelectNodes("*");
            foreach (XmlNode entity in objects)
            {
                if (!(entity is null))
                {
                    if (!(entity.LastChild is null))
                    {
                        if (parseUnit(entity, entities, path)) break;
                    }
                }
                //parseUnit(file, entities);
            }
        }
        catch (Exception e)
        {
            MessageBox.Show("Error parsing file " + path + "\n" + e.Message + "\n\nParsing will continue, but data will be missing");
        }
        
    }

    public static void parseObjects(entities entities)
    {
        entities.objects.Clear();
        entities.PlanetFiles.Clear();

        XmlDocument doc = readModXmlOrMeg("XML\\GameObjectFiles.xml", entities);
        XmlNode root = doc.DocumentElement;

        XmlNodeList files = root.SelectNodes("*");
        foreach (XmlNode file in files)
        {
            if(!(file is null))
            {
                if (!(file.LastChild is null))
                {
                    string filepath = file.InnerText.Trim().ToUpper();
                    if (filepath.Contains("PLANET"))
                    {
                        entities.PlanetFiles.Add(filepath);
                    }
                    else if (!(filepath.Contains("DEBUG_DUMMIES") || filepath.Contains("PROPS\\") || filepath.Contains("\\DEATH_CLONES") || filepath.Contains("PROJECTILE")))
                    {//Further effiency gains can probably be made. But segregating hardpoints might not be ok in the general case
                        parseObjectFile("XML\\" + file.InnerText.Trim(), entities);
                    }
                }
            }
        }

        entities.objects.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
    }

    public static void parseUnitFolder(List<string> files, entities entities)
    {
        //TODO check if new unit files exist
        foreach (string file in files)
        {
            XmlDocument doc = new XmlDocument();
            doc.PreserveWhitespace = true;
            doc.Load(file);
            XmlNode root = doc.DocumentElement;

            /*XmlNodeList spaces = root.SelectNodes("descendant::SpaceUnit");
            XmlNodeList grounds = root.SelectNodes("descendant::GroundCompany");
            XmlNodeList groundvehicles = root.SelectNodes("descendant::GroundVehicle");
            XmlNodeList indigs = root.SelectNodes("descendant::Indigenous_Unit");
            XmlNodeList groundinfantry = root.SelectNodes("descendant::GroundInfantry");
            XmlNodeList containers = root.SelectNodes("descendant::Container");
            XmlNodeList heroes = root.SelectNodes("descendant::HeroUnit"); //Apparently hero templates live here. Probably should make this whole process more extensible
            //todo read structures: either have to read all at once or figure out

            //XmlNodeList squadrons = root.SelectNodes("descendant::Squadron");
            //XmlNodeList ups = root.SelectNodes("descendant::DummyStructure");

            foreach (XmlNode unit in grounds)
            {
                parseUnit(unit, 1, file, entities, true);
            }

            foreach (XmlNode unit in spaces)
            {
                parseUnit(unit, 0, file, entities, true);
            }

            foreach (XmlNode unit in groundvehicles)
            {
                parseUnit(unit, 2, file, entities, true);
            }

            foreach (XmlNode unit in indigs)
            {
                parseUnit(unit, 2, file, entities, true);
            }

            foreach (XmlNode unit in groundinfantry)
            {
                parseUnit(unit, 2, file, entities, true); //7 originally, for now combine with vehicles
            }
            //Speed up later indexing by this value
            entities.spaceUnits.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
            entities.groundCompanies.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
            entities.groundUnits.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));

            foreach (XmlNode unit in heroes)
            {
                parseUnit(unit, 5, file, entities, true);
            }

            /*foreach (XmlNode unit in squadrons)
            {
                parseUnit(unit, 8, file, entities, true);
            }

            foreach (XmlNode unit in ups)
            {
                parseUnit(unit, 9, modfile);
            }

            foreach (XmlNode container in containers)
            {
                parseContainer(container, entities);
            }*/
        }
    }

    public static void parseHeroFolder(entities entities)
    {
        List<string> files = getModFiles("XML\\Heroes", "*.xml", entities);
        foreach (string file in files)
        {
            XmlDocument doc = new XmlDocument();
            doc.PreserveWhitespace = true;
            doc.Load(file);
            XmlNode root = doc.DocumentElement;

            /*XmlNodeList spaces = root.SelectNodes("descendant::UniqueUnit");
            XmlNodeList spaces2 = root.SelectNodes("descendant::GenericCommander");
            XmlNodeList grounds = root.SelectNodes("descendant::HeroCompany");
            XmlNodeList grounds2 = root.SelectNodes("descendant::GenericCommanderCompany");
            XmlNodeList groundinfantry = root.SelectNodes("descendant::GroundInfantry");
            XmlNodeList groundvehicles = root.SelectNodes("descendant::HeroUnit");

            foreach (XmlNode unit in grounds)
            {
                parseUnit(unit, 4, file, entities, true);
            }

            foreach (XmlNode unit in grounds2)
            {
                parseUnit(unit, 4, file, entities, true);
            }

            foreach (XmlNode unit in groundinfantry)
            {
                parseUnit(unit, 5, file, entities, true);
            }

            foreach (XmlNode unit in spaces)
            {
                parseUnit(unit, 3, file, entities, true);
            }

            foreach (XmlNode unit in spaces2)
            {
                parseUnit(unit, 3, file, entities, true);
            }

            foreach (XmlNode unit in groundvehicles)
            {
                parseUnit(unit, 5, file, entities, true);
            }*/
        }
    }

    public static void parseStructureFolder(entities entities)
    {
        List<string> files = getModFiles("XML\\Structures", "*.xml", entities);
        foreach (string file in files)
        {
            XmlDocument doc = new XmlDocument();
            doc.PreserveWhitespace = true;
            doc.Load(file);
            XmlNode root = doc.DocumentElement;

            /*XmlNodeList structs = root.SelectNodes("*");

            foreach (XmlNode unit in structs)
            {
                parseUnit(unit, 6, file, entities, true);
            }*/
        }

        entities.structures.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
    }

    public static void parseMEGs(entities entities, string vanillapath)
    {
        entities.MEGdata.Clear();
        entities.MEGentries.Clear();
        entities.MEGhashes.Clear();
        string path = getModFile("Megafiles.xml", entities); //todo add optional third arg to alway use vanilla? But get sound files working on vanilla first
        XmlDocument doc = new XmlDocument();
        doc.PreserveWhitespace = true;
        if (path == "")
        {
            MessageBox.Show("Meg data not found. Data may be missing.\n\nNote: submods cannot be loaded without using the Data Files menu to specify main mod data location");
            return;
        }
        doc.Load(path);

        XmlNode root = doc.DocumentElement;
        XmlNodeList megs = root.SelectNodes("*");
        int megindex = 0;
        List<string> megfiles = new List<string>();
        foreach (XmlNode meg in megs)
        {
            if (!(meg is null))
            {
                string megpath = getModFile(LastFolderOrFile(meg.InnerText), entities);
                if (File.Exists(megpath))
                {
                    megfiles.Add(megpath);
                }
            }
        }
        string[] soundmegs = Directory.GetFiles(vanillapath + "\\corruption\\Data\\Audio\\SFX");
        foreach(string megpath in soundmegs) megfiles.Add(megpath);
        soundmegs = Directory.GetFiles(vanillapath + "\\gamedata\\Data\\Audio\\SFX");
        foreach (string megpath in soundmegs) megfiles.Add(megpath);

        foreach (string megpath in megfiles)
        {
            bool saveMeg = false;
            int overwriteindex = -1;
            List<MEGentry> entriesinFile = new List<MEGentry>(); //Store new files separately until completion to catch new megs overwriting old
            byte[] megbytes = File.ReadAllBytes(megpath);
            int filenamecount = DatParser.make32(megbytes, 0);
            bool[] saveFiles = new bool[filenamecount];
            int[] finalindices = new int[filenamecount];
            int filecount = DatParser.make32(megbytes, 0);
            int byteid = 8;
            int finalindex = 0;
            for (int file = 0; file < filenamecount; file++)
            {
                int strlen = DatParser.make16(megbytes, byteid);
                byteid += 2;
                byte[] dest = new byte[strlen];
                Buffer.BlockCopy(megbytes, byteid, dest, 0, strlen);
                string str = RemoveTopLevelFolder(System.Text.Encoding.Default.GetString(dest)).ToUpper();
                byteid += strlen;

                string ext = Extension(str);
                if (ext == "XML" || ext == "LUA" || ext == "MTD" || ext == "TED" || ext == "TGA" || ext == "WAV") //todo ignore TGA except for MTCommandbar, don't save the whole meg for teds
                {
                    saveMeg = true; //Don't set for TED eventually
                    int hash = LookupUntemplateID(str);
                    overwriteindex = entities.MEGentries.FindIndex(x => x.hash == hash);
                    if (overwriteindex > -1)
                    {
                        bool loopit = true;
                        while (loopit)
                        {
                            int readhash = entities.MEGentries[overwriteindex].hash;
                            if (hash == readhash)
                            {
                                if (str == entities.MEGentries[overwriteindex].filename) loopit = false; //found matching hash and string
                                else overwriteindex++; //Hash collision, see if the next matches
                            }
                            else
                            {
                                loopit = false;
                                overwriteindex = -1; //there were only collisions
                            }
                        }
                    }

                    if (overwriteindex < 0)
                    {
                        finalindices[file] = finalindex;
                        finalindex++;
                        saveFiles[file] = true;
                        MEGentry entry = new MEGentry
                        {
                            filename = str,
                            hash = hash,
                            MEGid = megindex,
                        };
                        entriesinFile.Add(entry);
                    }
                    //handled in the loop for file size data
                }
            }
            for (int file = 0; file < filecount; file++)
            {
                byteid += 8;
                int len = DatParser.make32(megbytes, byteid);
                byteid += 4;
                int start = DatParser.make32(megbytes, byteid);
                byteid += 4;
                int nameindex = DatParser.make32(megbytes, byteid);
                byteid += 4;
                if (saveFiles[nameindex])
                {//todo read ted terrain byte here
                    int final = finalindices[nameindex]; //Used vs total in the file
                    MEGentry entry = entriesinFile[final];
                    entry.startindex = start;
                    entry.length = len;
                    entriesinFile[final] = entry;
                }
                if (overwriteindex > -1)
                {
                    MEGentry entry = entities.MEGentries[overwriteindex];
                    entry.MEGid = megindex;
                    entry.startindex = start;
                    entry.length = len;
                    entities.MEGentries[overwriteindex] = entry;
                }
            }

            if (saveMeg)
            {
                foreach (MEGentry entry in entriesinFile) entities.MEGentries.Add(entry);
                entities.MEGdata.Add(megbytes);
                megindex++;
                entities.MEGentries.Sort((s1, s2) => s1.hash.CompareTo(s2.hash));
            }
        }
    }

    public static void parseGameConstants(entities entities)
    {
        entities.SpaceArmors.Clear();
        entities.SpaceShields.Clear();
        entities.GroundArmors.Clear();
        entities.GroundShields.Clear();
        entities.AllArmors.Clear();
        entities.DamageTypes.Clear();
        entities.SpaceDamageTypes.Clear();
        entities.GroundDamageTypes.Clear();

        XmlDocument consts = readModXmlOrMeg("XML\\GameConstants.xml", entities);

        float ParseFloat(string xpath)
        {
            XmlNode node = consts.DocumentElement.SelectSingleNode("descendant::" + xpath);
            return float.Parse(fullTrim(node.InnerText), System.Globalization.CultureInfo.InvariantCulture);
        }

        entities.AutoResolveSettings.AttritionAllowanceFactor = ParseFloat("AutoResolveAttritionAllowanceFactor");
        entities.AutoResolveSettings.TransportLosses = ParseFloat("AutoResolveTransportLosses");
        entities.AutoResolveSettings.RetreatLoserAttrition = ParseFloat("RetreatAutoResolveLoserAttrition");
        entities.AutoResolveSettings.RetreatWinnerAttrition = ParseFloat("RetreatAutoResolveWinnerAttrition");
        entities.AutoResolveSettings.LoserAttrition = ParseFloat("AutoResolveLoserAttrition");
        entities.AutoResolveSettings.WinnerAttrition = ParseFloat("AutoResolveWinnerAttrition");

        XmlNode typedef = consts.DocumentElement.SelectSingleNode("descendant::Armor_Types");
        string[] types = ReadWhiteSpaceAsCommas(typedef.InnerText);
        foreach (string type in types)
        {
            if (type.Contains("ArmourS_") || type.Contains("ArmorS_")) entities.SpaceArmors.Add(type);
            else if (type.Contains("ShieldS_")) entities.SpaceShields.Add(type);
            else if (type.Contains("ArmourG_") || type.Contains("ArmorG_")) entities.GroundArmors.Add(type);
            else if (type.Contains("ShieldG_")) entities.GroundShields.Add(type);
            entities.AllArmors.Add(type); //Already populated from categories?

            ArmorMods armors = new ArmorMods();
            armors.armorType = type;
            armors.WeaponMods = new List<ArmorMod>();
            entities.ArmorIndexedMods.Add(armors);
        }
        typedef = consts.DocumentElement.SelectSingleNode("descendant::Damage_Types");
        types = fullTrim(typedef.InnerText).Split(',');
        foreach (string type in types)
        {
            entities.DamageTypes.Add(type);
            if (type.Contains("DamageS_")) entities.SpaceDamageTypes.Add(type);
            if (type.Contains("DamageL_")) entities.GroundDamageTypes.Add(type);
            WeaponMods weaps = new WeaponMods();
            weaps.weaponType = type;
            weaps.HpMods = new List<ArmorMod>();
            weaps.ShieldMods = new List<ArmorMod>();
            entities.ArmorMods.Add(weaps);
        }
        XmlNodeList moddefs = consts.DocumentElement.SelectNodes("descendant::Damage_To_Armor_Mod");
        foreach(XmlNode moddef in moddefs)
        {
            string[] mods = fullTrim(moddef.InnerText).Split(',');
            string damage = mods[0];
            string type = mods[1];
            float modifier = float.Parse(mods[2]);
            for (int i = 0; i < entities.ArmorIndexedMods.Count; i++)
            {
                if (entities.ArmorIndexedMods[i].armorType == type)
                {
                    ArmorMods armors = entities.ArmorIndexedMods[i];
                    ArmorMod mod = new ArmorMod();
                    mod.armorType = damage;
                    mod.modifier = modifier;
                    armors.WeaponMods.Add(mod);
                    entities.ArmorIndexedMods[i] = armors;
                    break;
                }
            }
            for (int i = 0; i < entities.ArmorMods.Count; i++)
            {
                if (entities.ArmorMods[i].weaponType == damage)
                {
                    WeaponMods weaps = entities.ArmorMods[i];
                    ArmorMod mod = new ArmorMod();
                    mod.armorType = type;
                    type = type.ToUpper();
                    mod.modifier = modifier;
                    if (type.Contains("SHIELD")) weaps.ShieldMods.Add(mod);
                    else if (type.Contains("ARMOR") || type.Contains("ARMOUR")) weaps.HpMods.Add(mod);
                    entities.ArmorMods[i] = weaps;
                    break;
                }
            }
            //else MessageBox.Show("Unrecognized damage type : " + damage + " attempting to set damage to " + mods[1]);
        }
        for (int i = 0; i < entities.ArmorMods.Count; i++)
        {
            float medianA = 1;
            float medianS = 1;
            entities.ArmorMods[i].HpMods.Sort((s1, s2) => s1.modifier.CompareTo(s2.modifier));
            entities.ArmorMods[i].ShieldMods.Sort((s1, s2) => s1.modifier.CompareTo(s2.modifier));
            List<ArmorMod> heavyFightersSuck = new List<ArmorMod>();
            foreach(ArmorMod armor in entities.ArmorMods[i].ShieldMods)
            {
                if (armor.armorType != "ShieldS_FighterHeavy") heavyFightersSuck.Add(armor); //Heavy fighter is not on sheet. On armor this is compensated by ArmourG_Hero also being there and 0, but shields need to be fixed a hard way 
            }
            int count = entities.ArmorMods[i].HpMods.Count;
            if(count > 0)
            {
                if (count % 2 == 1) medianA = entities.ArmorMods[i].HpMods[(count - 1) / 2].modifier;
                else medianA = (entities.ArmorMods[i].HpMods[(count) / 2 - 1].modifier + entities.ArmorMods[i].HpMods[(count) / 2].modifier) / 2;
            }
            count = heavyFightersSuck.Count;
            if(count > 0)
            {
                if (count % 2 == 1) medianS = heavyFightersSuck[(count - 1) / 2].modifier;
                else medianS = (heavyFightersSuck[(count) / 2 - 1].modifier + heavyFightersSuck[(count) / 2].modifier) / 2;
            }
            entities.ArmorMods[i].median = (medianA + medianS) / 2;
            entities.ArmorMods[i].medianA = medianA;
        }
        for (int i = 0; i < entities.ArmorIndexedMods.Count; i++)
        {
            //Hardcoding seems like the best way, these need to exactly match the sheet clacs
            string[] groundshields = { "DamageL_InfantryBlaster", "DamageL_AntiInfantryBlaster", "DamageL_AntiVehicleBlaster", "DamageL_Lightsaber", "DamageL_Ion" };
            string[] groundarmor = { "DamageL_InfantryBlaster", "DamageL_AntiInfantryBlaster", "DamageL_AntiVehicleBlaster", "DamageL_ProtonWarhead", "DamageL_ConcussionWarhead", "DamageL_ThermalWarhead", "DamageL_MassDriver", "DamageL_Lightsaber", "DamageL_Flak", "DamageL_Ion" };
            string[] spaceshields = { "DamageS_Laser", "DamageS_TurboIon", "DamageS_Turbolaser", "DamageS_Concussion", "DamageS_Flechette", "DamageS_Proton" };
            string[] spacearmor = { "DamageS_Laser", "DamageS_Turbolaser", "DamageS_Concussion", "DamageS_Flechette", "DamageS_Proton" };

            float sum = 0;
            int count = 0;
            bool checkall = true;
            string[] weapstocheck = groundshields;
            string armortype = entities.ArmorIndexedMods[i].armorType;
            if (armortype.Contains("ShieldG_"))
            {
                checkall = false;
            }
            else if (armortype.Contains("ArmourG_"))
            {
                checkall = false;
                weapstocheck = groundarmor;
            }
            else if (armortype.Contains("ShieldS_"))
            {
                checkall = false;
                weapstocheck = spaceshields;
            }
            else if (armortype.Contains("ArmourS_"))
            {
                checkall = false;
                weapstocheck = spacearmor;
            }
            foreach (ArmorMod weapon in entities.ArmorIndexedMods[i].WeaponMods) {
                if(checkall || weapstocheck.Contains(weapon.armorType))
                {
                    sum += weapon.modifier;
                    count++;
                }
            }
            if (count > 0)
            {
                entities.ArmorIndexedMods[i].average = sum / count;
                if (entities.ArmorIndexedMods[i].average > 0.9 && !armortype.Contains("Fighter")) entities.ArmorIndexedMods[i].average = 0.9F;
                entities.ArmorIndexedMods[i].average = 1 - entities.ArmorIndexedMods[i].average;
            }
            else entities.ArmorIndexedMods[i].average = 0; //Would be 0 except that it's capped
        }
    }

    public static void armorSetup(bool EawXmode, entities entities)
    {
        return;
    }

    public static void parseCategories(entities entities)
    {
        XmlDocument doc = readModXmlOrMeg("XML\\Enum\\GameObjectCategoryType.xml", entities);
        XmlNode root = doc.DocumentElement;
        XmlNodeList cats = root.SelectNodes("*");
        entities.SpaceCategories.Clear();
        entities.GroundCategories.Clear();
        entities.AllCategories.Clear();
        foreach (XmlNode cat in cats)
        {
            string name = cat.Name;
            ulong hex = Convert.ToUInt64(fullTrim(cat.InnerText), 16);

            entities.AllCategories.Add(name);
            if(hex < 256 && name != "None") entities.SpaceCategories.Add(name);
            else if (hex <= 4096) entities.GroundCategories.Add(name);
            if(name == "InfantryHero") entities.GroundCategories.Add(name);
            if (name == "VehicleHero") entities.GroundCategories.Add(name);
            if (name == "SpaceHero") entities.SpaceCategories.Add(name);
            entities.CategoryBitMasks[name] = hex;
        }
    }

    public static void parseFlags(entities entities)
    {
        XmlDocument doc = readModXmlOrMeg("XML\\Enum\\GameObjectPropertiesType.xml", entities);
        XmlNode root = doc.DocumentElement;
        XmlNodeList cats = root.SelectNodes("*");
        entities.AllFlags.Clear();
        foreach (XmlNode cat in cats)
        {
            string name = cat.Name;
            ulong hex = Convert.ToUInt64(fullTrim(cat.InnerText), 16);

            entities.AllFlags.Add(name);
        }
    }

    public static void parsemodid(entities entities)
    {
        string path = getModFile("XML\\Mod_Id.xml", entities);
        if (path == "")
        {
            entities.modid = "";
            return;
        }
        XmlDocument doc = new XmlDocument();
        doc.PreserveWhitespace = true;
        doc.Load(path);
        XmlNode root = doc.DocumentElement;
        XmlNodeList objects = root.SelectNodes("*");
        foreach (XmlNode id in objects)
        {
            entities.modid = id.Attributes[0].Value;
        }

        switch (entities.modid)
        {
            case "icw":
                entities.version = 34;
                if (File.Exists(getModFile("..\\TRChangelog35.txt", entities))) entities.version = 35;
                if (File.Exists(getModFile("..\\TRChangelog36.txt", entities))) entities.version = 40;
                if (File.Exists(getModFile("..\\TRChangelog40.txt", entities))) entities.version = 40;
                break;
            case "fotr":
                entities.version = 34;
                if (File.Exists(getModFile("..\\FotRChangelog15.txt", entities))) entities.version = 35;
                if (File.Exists(getModFile("..\\FotRChangelog16.txt", entities))) entities.version = 40;
                if (File.Exists(getModFile("..\\FotRChangelog20.txt", entities))) entities.version = 40;
                break;
            case "rev":
                entities.version = 34;
                if (File.Exists(getModFile("..\\RevChangelog05.txt", entities))) entities.version = 35;
                if (File.Exists(getModFile("..\\RevChangelog06.txt", entities))) entities.version = 40;
                if (File.Exists(getModFile("..\\RevChangelog10.txt", entities))) entities.version = 40;
                break;
        }
    }

    public static void parseProjectiles(entities entities)
    {
        entities.projectiles.Clear();
        XmlDocument projdoc = readModXmlOrMeg("XML\\GameObjectFiles.xml", entities);
        XmlNode projroot = projdoc.DocumentElement;

        XmlNodeList files = projroot.SelectNodes("*");

        foreach (XmlNode file in files)
        {
            if (!(file is null))
            {
                if (!(file.LastChild is null) && (entities.modid == "" || file.InnerText.ToUpper().Contains("PROJECTILE"))) //If an EaWX modid is defined, make a simplifiying assumption
                {
                    XmlDocument doc = readModXmlOrMeg("XML\\" + file.LastChild.Value.Trim(), entities);
                    XmlNode root = doc.DocumentElement;
                    if (root is null) continue;

                    XmlNodeList projectiles = root.SelectNodes("descendant::Projectile");

                    foreach (XmlNode proj in projectiles)
                    {
                        string name = proj.Attributes[0].Value;
                        string variantof = "";
                        string damageType = "";
                        float damageAmount = -1;
                        float blastRadius = -1;
                        float speed = -1;
                        float turn = -1;
                        bool shieldpierce = false;
                        XmlNode value = proj.SelectSingleNode("descendant::Variant_of_Existing_Type");
                        if (!(value is null))
                        {
                            if (!(value.LastChild is null))
                            {
                                variantof = fullTrim(value.LastChild.Value);
                            }
                        }
                        value = proj.SelectSingleNode("descendant::Variant_Of_Existing_Type"); //I hate capitalization
                        if (!(value is null))
                        {
                            if (!(value.LastChild is null))
                            {
                                variantof = fullTrim(value.LastChild.Value);
                            }
                        }
                        value = proj.SelectSingleNode("descendant::Damage_Type");
                        if (!(value is null))
                        {
                            if (!(value.LastChild is null))
                            {
                                damageType = fullTrim(value.LastChild.Value);
                            }
                        }
                        value = proj.SelectSingleNode("descendant::Projectile_Damage");
                        if (!(value is null))
                        {
                            if (!(value.LastChild is null))
                            {
                                damageAmount = float.Parse(value.LastChild.Value);
                            }
                        }
                        value = proj.SelectSingleNode("descendant::Projectile_Blast_Area_Damage");
                        if (!(value is null))
                        {
                            if (!(value.LastChild is null))
                            {//Overrides Projectile_Damage if nonzero
                                float amount = float.Parse(value.LastChild.Value);
                                if(damageAmount <= 0) damageAmount = amount;
                            }
                        }
                        value = proj.SelectSingleNode("descendant::Projectile_Blast_Area_Range");
                        if (!(value is null))
                        {
                            if (!(value.LastChild is null))
                            {
                                blastRadius += float.Parse(value.LastChild.Value);
                            }
                        }
                        value = proj.SelectSingleNode("descendant::Max_Speed");
                        if (!(value is null))
                        {
                            if (!(value.LastChild is null))
                            {
                                speed = float.Parse(value.LastChild.Value);
                            }
                        }
                        value = proj.SelectSingleNode("descendant::Max_Rate_Of_Turn");
                        if (!(value is null))
                        {
                            if (!(value.LastChild is null))
                            {
                                turn = float.Parse(value.LastChild.Value);
                            }
                        }
                        value = proj.SelectSingleNode("descendant::Projectile_Does_Shield_Damage");
                        if (!(value is null))
                        {
                            if (!(value.LastChild is null))
                            {
                                string target = value.LastChild.Value.ToUpper();
                                if (target.Contains("YES")) shieldpierce = true;
                            }
                        }
                        projectile project = new projectile
                        {
                            name = name,
                            variantof = variantof,
                            damageType = damageType,
                            damageAmount = damageAmount,
                            blastRadius = blastRadius,
                            speed = speed,
                            turn = turn,
                            shieldpierce = shieldpierce,
                        };
                        entities.projectiles.Add(project);
                    }
                }
            }
        }

        entities.projectiles.Sort((s1, s2) => s1.name.CompareTo(s2.name));

        entities.projectilehashes = new List<List<int>>();
        for (int i = 0; i < entities.projectiles.Count; i++)
        {
            int index = LookupUntemplateID(entities.projectiles[i].name.ToLower());
            if (entities.projectilehashes.Count <= index)
            {
                for (int j = entities.projectilehashes.Count; j <= index; j++) entities.projectilehashes.Add(new List<int>());
            }
            entities.projectilehashes[index].Add(i);
        }

        bool needs_templates = true;
        while (needs_templates)
        {
            needs_templates = false;
            for (int i = 0; i < entities.projectiles.Count; i++)
            {
                projectile proj = entities.projectiles[i];
                if (proj.variantof != "")
                {
                    int index = LookupUntemplateID(proj.variantof.ToLower());
                    for (int j = 0; j < entities.projectilehashes[index].Count; j++)
                    {
                        projectile proj2 = entities.projectiles[entities.projectilehashes[index][j]];
                        if (proj2.name == proj.variantof)
                        {
                            if (proj.damageType == "") proj.damageType = proj2.damageType;
                            if (proj.damageAmount < 0) proj.damageAmount = proj2.damageAmount;
                            if (proj.blastRadius < 0) proj.blastRadius = proj2.blastRadius;
                            if (proj.speed < 0) proj.speed = proj2.speed;
                            if (proj.turn < 0) proj.turn = proj2.turn;
                            proj.variantof = proj2.variantof;
                            if (proj2.variantof != "")
                            {
                                needs_templates = true; //Another iteration required
                            }
                            break;
                        }
                    }
                }

                entities.projectiles[i] = proj;
            }
        }

        for (int i = 0; i < entities.projectiles.Count; i++)
        {
            projectile proj = entities.projectiles[i];
            if (proj.damageType == "") proj.damageType = "Damage_Default";
            entities.projectiles[i] = proj;
        }
    }

    public static void parseHardpoints(entities entities)
    {//Must parse after projectiles
        entities.hardpoints.Clear();
        XmlDocument hpdoc = readModXmlOrMeg("XML\\HardPointDataFiles.xml", entities);
        XmlNode hproot = hpdoc.DocumentElement;

        XmlNodeList files = hproot.SelectNodes("*");

        foreach (XmlNode file in files)
        {
            if (!(file is null))
            {
                if (!(file.LastChild is null))
                {
                    string datafile = file.InnerText.Trim();
                    XmlDocument doc = readModXmlOrMeg("XML\\" + datafile, entities);
                    
                    XmlNode root = doc.DocumentElement;
                    if (root is null) continue; //Skip files that don't exist
                    XmlNodeList hardpoints = root.SelectNodes("descendant::HardPoint");

                    foreach (XmlNode hp in hardpoints)
                    {
                        string name = hp.Attributes[0].Value;
                        bool targetable = false;
                        string text = "";
                        string damageType = "Damage_Default";
                        string hpType = "";
                        string firesound = "";
                        string diesound = "";
                        float health = -1;
                        float damageAmount = -1;
                        float blastRadius = -1;
                        float recharge = -1; //average of max and min
                        float pulseCount = -1;
                        float pulseDelay = -1;
                        //float coneWidth = -1;
                        //float coneHeight = -1;
                        float fullsalvomod = 1;
                        float range = -1;
                        string proj = "";
                        List<float> inaccuracyAmounts = new List<float>();
                        List<string> inaccuracyTypes = new List<string>();
                        XmlNode value = hp.SelectSingleNode("descendant::Is_Targetable");
                        try
                        {
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    string target = value.LastChild.Value.ToUpper();
                                    if (target.Contains("YES")) targetable = true;
                                }
                            }
                            if (targetable) //Nontargetable hps have questionable reliability about making text that people can't see accurate
                            {
                                value = hp.SelectSingleNode("descendant::Tooltip_Text");
                                if (!(value is null))
                                {
                                    if (!(value.LastChild is null))
                                    {
                                        text = fullTrim(value.LastChild.Value);
                                    }
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Fire_Projectile_Type");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    proj = fullTrim(value.LastChild.Value);
                                    string lower = proj.ToLower();
                                    bool notfound = true;
                                    int index = LookupUntemplateID(proj);
                                    if(index < entities.projectilehashes.Count)
                                    {
                                        for (int j = 0; j < entities.projectilehashes[index].Count; j++)
                                        {
                                            projectile project = entities.projectiles[entities.projectilehashes[index][j]];
                                            if (project.name.ToLower() == lower)
                                            {
                                                damageType = project.damageType;
                                                damageAmount = project.damageAmount;
                                                blastRadius = project.blastRadius;
                                                notfound = false;
                                                break;
                                            }
                                        }
                                    }
                                    if (notfound && proj != "") entities.readerrors += "\nCannot find projectile type " + fullTrim(value.LastChild.Value) + " for hardpoint " + name;
                                    if (text == "") text = proj;
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Type");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    hpType = fullTrim(value.LastChild.Value);
                                    if (text == "") text = hpType;
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Health");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    health = float.Parse(value.LastChild.Value);
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Fire_Min_Recharge_Seconds");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    float rcharge = float.Parse(value.LastChild.Value);
                                    if (recharge < 0) recharge = rcharge;
                                    else recharge = (recharge + rcharge) / 2;
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Fire_Max_Recharge_Seconds");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    float rcharge = float.Parse(value.LastChild.Value);
                                    if (recharge < 0) recharge = rcharge;
                                    else recharge = (recharge + rcharge) / 2;
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Fire_Pulse_Count");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    pulseCount = float.Parse(value.LastChild.Value);
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Fire_Pulse_Delay_Seconds");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    pulseDelay = float.Parse(value.LastChild.Value);
                                }
                            }
                            /*value = hp.SelectSingleNode("descendant::Fire_Cone_Width");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    coneWidth = float.Parse(value.LastChild.Value);
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Fire_Cone_Height");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    coneHeight = float.Parse(value.LastChild.Value);
                                }
                            }*/
                            value = hp.SelectSingleNode("descendant::Fire_Range_Distance");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    range = float.Parse(value.LastChild.Value);
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Full_Salvo_Weapon_Delay_Multiplier");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    fullsalvomod = float.Parse(value.LastChild.Value);
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Fire_Category_Restrictions");
                            if (!(value is null))
                            {
                                XmlNode res = value.LastChild;
                                if (!(res is null))
                                {
                                    string[] split = fullTrim(res.Value).Split(',');
                                    foreach (string restrict in split)
                                    {
                                        inaccuracyTypes.Add(restrict);
                                        inaccuracyAmounts.Add(100);
                                    }
                                }
                            }
                            value = hp.SelectSingleNode("descendant::Fire_SFXEvent");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null)) firesound = value.InnerText.Trim();
                            }
                            value = hp.SelectSingleNode("descendant::Death_Explosion_SFXEvent");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null)) diesound = value.InnerText.Trim();
                            }
                            XmlNodeList inaccs = hp.SelectNodes("descendant::Fire_Inaccuracy_Distance");
                            foreach (XmlNode inacc in inaccs)
                            {
                                if (!(inacc is null))
                                {
                                    if (!(inacc.LastChild is null))
                                    {
                                        string[] vals = fullTrim(inacc.LastChild.Value).Split(',');
                                        if (vals.Length > 1)
                                        {
                                            inaccuracyTypes.Add(vals[0]);
                                            inaccuracyAmounts.Add(float.Parse(vals[1]));
                                        }
                                    }
                                }
                            }
                        }
                        catch { }
                        hardpoint hard = new hardpoint
                        {
                            name = name,
                            text = Find_Text_Entry(text, entities),
                            projectile = proj,
                            quantity = 1,
                            damageType = damageType,
                            hpType = hpType,
                            targetable = targetable,
                            hp = health,
                            damageAmount = damageAmount,
                            blastRadius = blastRadius,
                            recharge = recharge,
                            pulseCount = pulseCount,
                            pulseDelay = pulseDelay,
                            //coneWidth = coneWidth,
                            //coneHeight = coneHeight,
                            range = range,
                            inaccuracyTypes = inaccuracyTypes,
                            inaccuracyAmounts = inaccuracyAmounts,
                            fullsalvomod = fullsalvomod,
                            firesound = firesound,
                            diesound = diesound,
                            datafile = datafile,
                        };
                        entities.hardpoints.Add(hard);
                    }
                }
            }
        }
        entities.hardpoints.Sort((s1, s2) => s1.name.CompareTo(s2.name));

        entities.hardpointhashes = new List<List<int>>();
        for (int i = 0; i < entities.hardpoints.Count; i++)
        {
            int index = LookupUntemplateID(entities.hardpoints[i].name);
            if (entities.hardpointhashes.Count <= index)
            {
                for (int j = entities.hardpointhashes.Count; j <= index; j++) entities.hardpointhashes.Add(new List<int>());
            }
            entities.hardpointhashes[index].Add(i);
        }
    }

    public static void parseSFX(entities entities)
    {
        entities.sfx.Clear();
        XmlDocument hpdoc = readModXmlOrMeg("XML\\SFXEventFiles.xml", entities);
        XmlNode hproot = hpdoc.DocumentElement;

        XmlNodeList files = hproot.SelectNodes("*");

        foreach (XmlNode file in files)
        {
            if (!(file is null))
            {
                if (!(file.LastChild is null))
                {
                    string sourcefile = file.InnerText.Trim();
                    XmlDocument doc = readModXmlOrMeg("XML\\" + sourcefile, entities);

                    XmlNode root = doc.DocumentElement;
                    if (root is null) continue; //Skip files that don't exist
                    XmlNodeList effects = root.SelectNodes("*");

                    foreach (XmlNode effect in effects)
                    {
                        string name = effect.Attributes[0].Value;
                        int minpitch = -1;
                        int maxpitch = -1;
                        string[] samples = new string[0];
                        XmlNode value = effect.SelectSingleNode("descendant::Samples");
                        try
                        {
                            if (!(value is null))
                            {
                                samples = ReadWhiteSpaceAsCommas(value.InnerText);
                            }
                            value = effect.SelectSingleNode("descendant::Min_Pitch");
                            if (!(value is null))
                            {
                                minpitch = int.Parse(value.InnerText);
                            }
                            value = effect.SelectSingleNode("descendant::Max_Pitch");
                            if (!(value is null))
                            {
                                maxpitch = int.Parse(value.InnerText);
                            }
                        }
                        catch { }
                        sfx sfx = new sfx
                        {
                            name = name,
                            sourcefile = sourcefile,
                            samples = samples,
                            minpitch = minpitch,
                            maxpitch = maxpitch,
                        };
                        entities.sfx.Add(sfx);
                    }
                }
            }
        }
    }

    public static bool IsHiddenObject(unit unit)
    {//Conditions that mean it should never be displayed
        return (unit.unitname.Contains("_Dummy") || unit.unitname.Contains("_Marker") || unit.unitname.Contains("ZLayer") || unit.unitname.Contains("INFLUENCE_") || unit.unitname.Contains("Ship_Crew_Tier_") || unit.unitname.Contains("Cinematic_") || unit.datafile.Contains("Mod_Id"));
    }

    public static bool IsSkirmishObject(unit unit)
    {
        return unit.unitname.Contains("Skirmish_") || unit.unitname.Contains("_Buildable") || (unit.unitname.Contains("_MP") && !unit.unitname.Contains("_MP_"));
    }

    public static bool IsTransportObject(unit unit)
    {
        return unit.behaviors.Contains("TRANSPORT");
    }

    public static bool IsDeathClone(unit unit)
    {
        return unit.deathAnim != "";
    }

    public static bool IsGroundWar(unit unit)
    {
        return unit.unitname.Contains("GROUNDWAR_") || unit.unitname.Contains("GW_");
    }

    public static bool IsSurvivalObject(unit unit)
    {
        return unit.unitname.Contains("Survival_");
    }

    public static bool IsMissionObject(unit unit)
    {
        return unit.unitname.Contains("Convoy_") || (unit.unitname.Contains("Mission_") && !unit.username.Contains("Mission")); //Need to catch Mission_Ajuur but not Mission_Vao
    }

    public static bool IsCapturedObject(unit unit)
    {
        return unit.unitname.Contains("_Captured");
    }

    public static bool IsTemplate(unit unit)
    {
        return unit.unitname.Contains("Template_") || unit.unitname.Contains("_Template");
    }

    public static bool categoryFilter(unit unit, List<int> categories)
    {
        bool regular = true;
        if (IsSkirmishObject(unit))
        {
            regular = false;
            if (!categories.Contains(1)) return false;
        }
        if (IsTransportObject(unit))
        {
            regular = false;
            if (!categories.Contains(2)) return false;
        }
        if (IsMissionObject(unit))
        {
            regular = false;
            if (!categories.Contains(3)) return false;
        }
        if (IsGroundWar(unit))
        {
            regular = false;
            if (!categories.Contains(4)) return false;
        }
        if (IsSurvivalObject(unit))
        {
            regular = false;
            if (!categories.Contains(5)) return false;
        }
        if (IsCapturedObject(unit))
        {
            regular = false;
            if (!categories.Contains(6)) return false;
        }
        if (IsTemplate(unit))
        {
            regular = false;
            if (!categories.Contains(7)) return false;
        }
        if (regular)
        {
            if (!categories.Contains(0)) return false;
        }
        return true;
    }

    public static bool squadronsizefilter(unit unit, List<int> sizes)
    {
        if (unit.unitname.Contains("_Half"))
        {
            if (!sizes.Contains(2)) return false;
        }
        else if (unit.unitname.Contains("_Double"))
        {
            if (!sizes.Contains(3)) return false;
        }
        else if (unit.unitname.Contains("_Triple"))
        {
            if (!sizes.Contains(4)) return false;
        }
        else if (unit.unitname.Contains("_Third"))
        {
            if (!sizes.Contains(5)) return false;
        }
        else if (unit.unitname.Contains("_Squadron"))
        {
            if (!sizes.Contains(1)) return false;
        }
        else
        {
            if (!sizes.Contains(0)) return false;
        }
        return true;
    }

    public static string ReadXMLElement(string line)
    {
        int start = line.IndexOf(">") + 1;
        int end = line.LastIndexOf("<");

        return line.Substring(start, end - start);
    }

    public static bool CheckLuaIndex(string ID, string line)
    {
        return (line.Contains(ID + " = ") && !line.Contains("_" + ID)) || line.Contains("[\"" + ID + "\"]"); //The second bit hopefully catches all such cases like EMPIRE matching ETERNAL_EMPIRE.
    }

    public static void parseFactions(entities entities)
    {
        entities.factions.Clear();

        XmlDocument fcdoc = readModXmlOrMeg("XML\\FactionFiles.xml", entities);
        XmlNode fcroot = fcdoc.DocumentElement;

        XmlNodeList files = fcroot.SelectNodes("*");

        string[] gameconstants = new string[0];
        List<string> paths = new List<string>();//Check several old ways of doing this fr backwards compatibility
        paths.Add(getModFile("Scripts\\Library\\GameConstants.lua", entities));
        paths.Add(getModFile("Scripts\\Library\\eawx-mod-" + entities.modid + "\\GameConstants.lua", entities));

        foreach (string path in paths)
        {
            if (path != "") //fail return for getModFile
            {
                gameconstants = File.ReadAllLines(path);
                break;
            }
        }
        int factionNameStart = Array.FindIndex(gameconstants, s => s.Contains("ALL_FACTION_NAMES"));
        int factionColorStart = Array.FindIndex(gameconstants, s => s.Contains("FACTION_COLORS"));
        int factionAbbrevStart = Array.FindIndex(gameconstants, s => s.Contains("ALL_FACTION_ABBREVIATIONS"));
        int factionAIStart = Array.FindIndex(gameconstants, s => s.Contains("ALL_FACTIONS_AI"));
        int factionAliasStart = Array.FindIndex(gameconstants, s => s.Contains("ALIASES"));

        int limit = factionNameStart - factionColorStart;

        foreach (XmlNode file in files)
        {
            if (!(file.LastChild is null))
            {
                string filename = file.LastChild.Value.Trim();
                XmlDocument doc = readModXmlOrMeg("XML\\" + filename, entities);
                XmlNode root = doc.DocumentElement;

                var factions = root.SelectNodes("*");
                foreach (XmlElement faction in factions)
                {
                    faction newfaction = new faction();
                    string name = faction.GetAttribute("Name");
                    try
                    {
                        string id = faction.SelectSingleNode("descendant::Text_ID").InnerText.Trim();
                        string color = faction.SelectSingleNode("descendant::Color").InnerText.Trim();
                        string taccolor = faction.SelectSingleNode("descendant::No_Colorization_Color").InnerText.Trim();
                        bool playable = faction.SelectSingleNode("descendant::Is_Playable").InnerText.ToLower().Contains("true");
                        XmlNode node = faction.SelectSingleNode("descendant::BTS");
                        string BTS = "";
                        if (!(node is null) && !(node.InnerText is null))
                        {
                            BTS = node.InnerText.Trim().Replace("\t", "");
                        }


                        int[] col = ReadXMLCSV(color);
                        int[] tcol = ReadXMLCSV(taccolor);

                        newfaction.codename = name;
                        newfaction.textname = Find_Text_Entry(id, entities);
                        newfaction.color = col;
                        newfaction.tcolor = tcol;
                        newfaction.playable = playable;
                        newfaction.BTS = BTS;

                        string LuaName = name.ToUpper();
                        newfaction.luaname = "";
                        for (int i = factionNameStart; i < factionNameStart + limit; i++)
                        {
                            string line = gameconstants[i];
                            if (CheckLuaIndex(LuaName, line))
                            {
                                newfaction.luaname = line.Substring(line.IndexOf("\"") + 1, line.LastIndexOf("\"") - line.IndexOf("\"") - 1);
                                if (newfaction.luaname == "REPORT_THIS_PROTEUS_BUG_B") //Probably best to hide this, but it's always going to be a bit weird when it shares an ID with nonplayable
                                {
                                    newfaction.luaname = "Minor Warlords";
                                }
                                break;
                            }
                        }
                        newfaction.abbreviation = "";
                        for (int i = factionAbbrevStart; i < factionAbbrevStart + limit; i++)
                        {
                            string line = gameconstants[i];
                            if (CheckLuaIndex(LuaName, line))
                            {
                                newfaction.abbreviation = line.Substring(line.IndexOf("\"") + 1, line.LastIndexOf("\"") - line.IndexOf("\"") - 1);
                                break;
                            }
                        }
                        newfaction.ai = "";
                        for (int i = factionAIStart; i < factionAIStart + limit; i++)
                        {
                            string line = gameconstants[i];
                            if (CheckLuaIndex(LuaName, line))
                            {
                                newfaction.ai = line.Substring(line.IndexOf("\"") + 1, line.LastIndexOf("\"") - line.IndexOf("\"") - 1);
                                break;
                            }
                        }
                        newfaction.alias = newfaction.codename;
                        for (int i = factionAliasStart; i < factionAliasStart + limit; i++)
                        {
                            string line = gameconstants[i];
                            if (line.Contains("}")) break;
                            if (CheckLuaIndex(LuaName, line))
                            {
                                line = line.Trim();
                                newfaction.alias = line.Substring(line.IndexOf("=") + 3, line.LastIndexOf("\"") - line.IndexOf("=") - 3);
                                break;
                            }

                        }
                        newfaction.lcolor = new int[] { 0, 0, 0, 255 };
                        for (int i = factionColorStart; i < factionColorStart + limit; i++)
                        {
                            string line = gameconstants[i];
                            if (CheckLuaIndex(LuaName, line))
                            {
                                //line = line.Substring(line.LastIndexOf("-") + 1, line.Length - line.LastIndexOf("-") - 1); //strip out any inline comments
                                int comm = line.IndexOf("--");
                                if (comm >= 0)
                                {
                                    line = line.Substring(0, comm);
                                }
                                string[] colors = (line.Substring(line.IndexOf("{") + 1, line.LastIndexOf("}") - line.IndexOf("{") - 1)).Split(',');
                                for (int j = 0; j < colors.Length || j < 3; j++)
                                {
                                    string comp = colors[j];
                                    comp = comp.Substring(comp.LastIndexOf("=") + 1, comp.Length - comp.LastIndexOf("=") - 1).Trim();
                                    newfaction.lcolor[j] = int.Parse(comp);
                                }
                                break;
                            }
                        }


                        entities.factions.Add(newfaction);
                    }
                    catch (Exception e)
                    {
                        MessageBox.Show("Error parsing faction " + name + "\n" + e.Message + "\n\nParsing will continue, but data will be missing");
                    }
                }
            }
        }
    }

    public static string getTerrainType(string map, entities entities)
    {
        int terraintype = getTerrainIndex(map, entities);

        return getTerrainName(terraintype); ;
    }

    public static Color getTerrainColor(int terraintype)
    {
        Color corenne = new Color();
        switch (terraintype)
        {
            default:
                corenne = Color.LawnGreen; //"Temperate"
                break;
            case 1:
                corenne = Color.Snow; //"Arctic"
                break;
            case 2:
                corenne = Color.SandyBrown; //"Desert"
                break;
            case 3:
                corenne = Color.ForestGreen; //"Forest"
                break;
            case 4:
                corenne = Color.SaddleBrown; //"Swamp"
                break;
            case 5:
                corenne = Color.Red; //"Volcanic"
                break;
            case 6:
                corenne = Color.Gray; //"Urban"
                break;
            case 7:
                corenne = Color.RoyalBlue; //"Space"
                break;
        }
        return corenne;
    }

    public static string getTerrainName(int terraintype)
    {
        string mapTerrain = "";
        switch (terraintype)
        {
            default:
                mapTerrain = "Temperate";
                break;
            case 1:
                mapTerrain = "Arctic";
                break;
            case 2:
                mapTerrain = "Desert";
                break;
            case 3:
                mapTerrain = "Forest";
                break;
            case 4:
                mapTerrain = "Swamp";
                break;
            case 5:
                mapTerrain = "Volcanic";
                break;
            case 6:
                mapTerrain = "Urban";
                break;
            case 7:
                mapTerrain = "Space";
                break;
        }
        return mapTerrain;
    }

    public static int getTerrainIndex(string map, entities entities)
    {
        int terraintype = -1;
        
        int presaved = entities.mapcache.FindIndex(s => s == map);
        if (presaved >= 0) terraintype = entities.terraincache[presaved];
        else
        {
            string mappath = getModFile("Art\\Maps\\" + map, entities); //todo get preread value from meg
            if (mappath != "")
            {
                byte[] data = File.ReadAllBytes(mappath); //byte 46 is terrain type
                terraintype = data[46];
            }
        }

        return terraintype;
    }

    public static void parsePlanets(entities entities, bool allplanets = false)
    {
        entities.Planets.Clear();
        entities.PlanetBounds = 0;
        foreach (string file in entities.PlanetFiles)
        {
            XmlDocument doc = new XmlDocument();
            if (allplanets) doc.Load(entities.modpaths[entities.modpaths.Count - 1] + "\\XML\\Planets.xml");
            else if(entities.modid != "") doc.Load(getModFile("XML\\Planets.xml",entities)); //Various planets that don't really count are in other files (testing GCs, loaders...)
            else doc = readModXmlOrMeg("XML\\" + file, entities);

            if (doc is null) continue; //Todo: in theory, someone could mix planets into a unit file. Split planet parsing into its own function and call if a planet is found in the main parse objects
            XmlNode root = doc.DocumentElement;
            if (root is null) continue;
            XmlNodeList planets = root.SelectNodes("*");
            foreach (XmlNode planet in planets)
            {
                string codename = planet.Attributes[0].Value;
                try
                {
                    string username = "";
                    string description = "";
                    string population_desc = "";
                    string fauna = "";
                    string variant = "";
                    float x = 0;
                    float y = 0;
                    int credits = -1;
                    int shipyard = 0;
                    int land_structures = -1;
                    int max_starbase = -1;
                    int pop = -1;
                    string groundMap = "";
                    string spaceMap = "";
                    string weather = "";
                    bool has_ground = false;
                    bool tradehub = false;

                    XmlNode value = planet.SelectSingleNode("descendant::Text_ID");
                    if (!(value is null))
                    {
                        if (!Text_Entry_Exists(value.InnerText, entities)) entities.readerrors += "\nText " + value.InnerText + " not found for " + codename;
                        username = Find_Text_Entry(value.InnerText, entities);
                    }
                    value = planet.SelectSingleNode("descendant::Galactic_Position");
                    if (!(value is null))
                    {
                        string[] split = ReadWhiteSpaceAsCommas(value.InnerText);
                        x = Single.Parse(split[0]);
                        y = Single.Parse(split[1]);
                        entities.PlanetBounds = Math.Max(entities.PlanetBounds, x);
                        entities.PlanetBounds = Math.Max(entities.PlanetBounds, -x);
                        entities.PlanetBounds = Math.Max(entities.PlanetBounds, y);
                        entities.PlanetBounds = Math.Max(entities.PlanetBounds, -y);
                    }
                    value = planet.SelectSingleNode("descendant::Planet_Surface_Accessible");
                    if (!(value is null))
                    {
                        if (value.InnerText.ToLower().Contains("yes")) has_ground = true;
                    }
                    value = planet.SelectSingleNode("descendant::Describe_History");
                    if (!(value is null))
                    {
                        description = value.InnerText;
                        if (!Text_Entry_Exists(value.InnerText, entities)) entities.readerrors += "\nText " + value.InnerText + " not found for " + codename;
                    }
                    value = planet.SelectSingleNode("descendant::Describe_Population");
                    if (!(value is null))
                    {
                        population_desc = value.InnerText;
                        if (!Text_Entry_Exists(value.InnerText, entities)) entities.readerrors += "\nText " + value.InnerText + " not found for " + codename;
                    }
                    value = planet.SelectSingleNode("descendant::Describe_Wildlife");
                    if (!(value is null))
                    {
                        fauna = value.InnerText;
                        if (!Text_Entry_Exists(value.InnerText, entities)) entities.readerrors += "\nText " + value.InnerText + " not found for " + codename;
                    }
                    value = planet.SelectSingleNode("descendant::Encyclopedia_Weather_Name");
                    if (!(value is null))
                    {
                        weather = value.InnerText;
                        if (value.InnerText != "" && !Text_Entry_Exists(value.InnerText, entities)) entities.readerrors += "\nText " + value.InnerText + " not found for " + codename;
                        if (weather.Contains("_TRADE")) tradehub = true;

                    }
                    /*value = planet.SelectSingleNode("descendant::Terrain");
                    if (!(value is null))
                    {
                        terrain = value.InnerText;
                    }*/
                    value = planet.SelectSingleNode("descendant::Planet_Credit_Value");
                    if (!(value is null))
                    {
                        credits = (int)float.Parse(value.InnerText);
                    }
                    value = planet.SelectSingleNode("descendant::Special_Structures_Land");
                    if (!(value is null))
                    {
                        land_structures = ReadIntFromString(value.InnerText);
                    }
                    value = planet.SelectSingleNode("descendant::Max_Space_Base");
                    if (!(value is null))
                    {
                        max_starbase = ReadIntFromString(value.InnerText);
                    }
                    value = planet.SelectSingleNode("descendant::Additional_Population_Capacity");
                    if (!(value is null))
                    {
                        pop = ReadIntFromString(value.InnerText);
                    }
                    value = planet.SelectSingleNode("descendant::Planet_Ability_Name");
                    if (!(value is null))
                    {
                        switch (value.InnerText)
                        {
                            case "TEXT_PLANET_LIGHT":
                                shipyard = 1;
                                break;
                            case "TEXT_PLANET_HEAVY":
                                shipyard = 2;
                                break;
                            case "TEXT_PLANET_CAPITAL":
                                shipyard = 3;
                                break;
                            case "TEXT_PLANET_DREAD":
                                shipyard = 4;
                                break;
                        }
                    }
                    value = planet.SelectSingleNode("descendant::Land_Tactical_Map");
                    if (!(value is null))
                    {
                        groundMap = value.InnerText;
                    }
                    value = planet.SelectSingleNode("descendant::Space_Tactical_Map");
                    if (!(value is null))
                    {
                        spaceMap = value.InnerText;
                    }

                    value = planet.SelectSingleNode("descendant::Variant_Of_Existing_Type");
                    if (!(value is null))
                    {
                        if (!(value.LastChild is null)) variant = fullTrim(value.LastChild.Value);
                    }

                    planet planet_obj = new planet
                    {
                        codename = codename,
                        username = username,
                        desc_history = description,
                        variantof = variant,
                        x_coord = x,
                        y_coord = -y, //Inversion intentional
                        credits = credits,
                        groundMap = groundMap,
                        spaceMap = spaceMap,
                        terrain_id = -1,
                        has_ground = has_ground,
                        desc_pop = population_desc,
                        shipyard = shipyard,
                        desc_fauna = fauna,
                        land_structures = land_structures,
                        max_starbase = max_starbase,
                        desc_weather = weather,
                        tradehub = tradehub,
                        pop = pop,
                        sortstring = username,
                    };
                    entities.Planets.Add(planet_obj);
                }
                catch (Exception e)
                {
                    MessageBox.Show("Error reading planet " + codename + "\n" + e.Message);
                }
            }

            if (allplanets || entities.modid != "") break;
        }

        bool needs_templates = true;
        while (needs_templates)
        {
            needs_templates = false;
            for (int i = 0; i < entities.Planets.Count; i++)
            {
                planet planet = entities.Planets[i];
                if (planet.variantof != "")
                {
                    planet planet2 = entities.Planets.FirstOrDefault(s => String.Equals(s.codename, planet.variantof, StringComparison.OrdinalIgnoreCase));
                    if (String.Equals(planet2.codename, planet.variantof, StringComparison.OrdinalIgnoreCase))
                    {
                        planet.variantof = planet2.variantof;
                        if (planet2.variantof != "") needs_templates = true; //Another iteration required
                        planet.has_ground = planet2.has_ground; //wrong but I don't feel like coding an indeterminate state for the edge case where that comes up
                        if (planet.username == "")
                        {
                            planet.username = planet2.username;
                            planet.sortstring = planet.username;
                        }
                        if (planet.desc_history == "") planet.desc_history = planet2.desc_history;
                        if (planet.desc_pop == "") planet.desc_pop = planet2.desc_pop;
                        if (planet.desc_fauna == "") planet.desc_fauna = planet2.desc_fauna;
                        if (planet.desc_weather == "") planet.desc_weather = planet2.desc_weather;
                        if (planet.groundMap == "") planet.groundMap = planet2.groundMap;
                        if (planet.spaceMap == "") planet.spaceMap = planet2.spaceMap;
                        if (planet.x_coord == 0) planet.x_coord = planet2.x_coord;
                        if (planet.y_coord == 0) planet.y_coord = planet2.y_coord;
                        if (planet.credits < 0) planet.credits = planet2.credits;
                        if (planet.land_structures < 0) planet.land_structures = planet2.land_structures;
                        if (planet.max_starbase < 0) planet.max_starbase = planet2.max_starbase;
                        if (planet.pop < 0) planet.pop = planet2.pop;

                        entities.Planets[i] = planet;
                    }
                }
            }
        }

        entities.Planets.Sort((s1, s2) => s1.codename.CompareTo(s2.codename));
    }

    public static void parseGCs(entities entities)
    {
        entities.Conquests.Clear();
        XmlDocument gcdoc = readModXmlOrMeg("XML\\CampaignFiles.xml", entities);
        XmlNode gcroot = gcdoc.DocumentElement;

        XmlNodeList files = gcroot.SelectNodes("*");

        foreach (XmlNode file in files)
        {
            if (!(file is null))
            {
                if (!(file.LastChild is null))
                {
                    string filename = "XML\\" + file.LastChild.Value.Trim();
                    XmlDocument doc = readModXmlOrMeg(filename, entities);

                    XmlNode root = doc.DocumentElement;
                    if (root is null) continue; //Skip files that don't exist
                    XmlNodeList campaigns = root.SelectNodes("*");

                    foreach (XmlNode campaign in campaigns)
                    {
                        string codename = campaign.Attributes[0].Value;
                        bool CCoGM = false;
                        if (codename.Contains("_CCoGM"))
                        {
                            CCoGM = true;
                            //codename = codename.Replace("_CCoGM", "");
                        }
                        string set = "";
                        string username = "";
                        string desc = "";
                        string[] planets = new string[0];
                        string faction = "";
                        string[] routes = new string[0];
                        List<string> factionsPresent = new List<string>();
                        List<string> StoryPlots = new List<string>();
                        List<List<string>> forceOwner = new List<List<string>>();
                        List<List<string>> forceLocation = new List<List<string>>();
                        List<List<string>> forceType = new List<List<string>>();
                        GCType Type = GCType.Infinity; //Probably the most useful default case
                        if (filename.Contains("\\Progressive\\")) Type = GCType.Progressive;
                        else if (filename.Contains("\\Regional\\")) Type = GCType.Regional;
                        else if (filename.Contains("\\Historical\\")) Type = GCType.Historical;
                        else if (filename.Contains("\\Custom\\") && !filename.Contains("_Influencers_Era_1") || filename.Contains("\\FTGU\\") && !filename.Contains("FTGU_Era_1")) Type = GCType.InfinityLayoutCopy;

                        bool addCampaign = true;

                        XmlNode value = campaign.SelectSingleNode("descendant::Campaign_Set");
                        try
                        {
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    set = value.LastChild.Value.Trim();
                                }
                            }
                            //if (CCoGM) set = set.Replace("_CCoGM", "");
                            if (set.Contains("Era")) username = set.Replace("_"," ");
                            else
                            {
                                value = campaign.SelectSingleNode("descendant::Text_ID");
                                if (!(value is null))
                                {
                                    if (!(value.LastChild is null))
                                    {
                                        username = Find_Text_Entry(fullTrim(value.LastChild.Value), entities);
                                    }
                                }
                            }
                            value = campaign.SelectSingleNode("descendant::Description_Text"); //todo read lua instead if present
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    desc = fullTrim(value.LastChild.Value);
                                }
                            }
                            value = campaign.SelectSingleNode("descendant::Locations");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    planets = ReadWhiteSpaceAsCommas(value.InnerText);
                                    if (planets.Length <= 5) continue; //It's some loader or other such fake GC, hopefully
                                }
                            }
                            value = campaign.SelectSingleNode("descendant::Trade_Routes");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    routes = ReadWhiteSpaceAsCommas(value.LastChild.Value);
                                }
                            }
                            value = campaign.SelectSingleNode("descendant::Starting_Active_Player");
                            if (!(value is null))
                            {
                                if (!(value.LastChild is null))
                                {
                                    if (CCoGM) faction = "CCoGM";
                                    else faction = fullTrim(value.LastChild.Value);

                                    bool match = false;
                                    for (int i = entities.Conquests.Count-1; i >= 0; i--) //It'll almost alway be the last one
                                    {
                                        galacticConquest conq = entities.Conquests[i];
                                        if (conq.campaign_set == set)
                                        {
                                            match = true;
                                            bool match2 = false;
                                            if (conq.planets.Length == planets.Length)
                                            {
                                                bool match3 = false;
                                                for(int j = 0; j < planets.Length; j++)
                                                {
                                                    if (conq.planets[j] != planets[j])
                                                    {
                                                        match3 = true;
                                                        break;
                                                    }
                                                }
                                                if (match3)
                                                {
                                                    if (!conq.username.Contains("{"))
                                                    {
                                                        conq.username = conq.username += " {" + FactionNameFromCode(conq.factionsPlayable[0], entities) + "}"; //todo May need to handle cases for multiple factions that share layout but not with others? Custom FTGU Proteus is probably fine like this. A few lines down too. Twice
                                                        entities.Conquests[i] = conq;
                                                    }
                                                    break;
                                                }
                                                match2 = true;
                                            }
                                            if (match2)
                                            {
                                                conq.factionsPlayable.Add(faction);
                                                conq.campaignNames?.Add(codename);
                                                XmlNodeList valuez = campaign.SelectNodes("descendant::Starting_Forces");
                                                List<string> owners = new List<string>();
                                                List<string> locations = new List<string>();
                                                List<string> types = new List<string>();
                                                foreach (XmlNode force in valuez)
                                                {
                                                    string[] forcedata = ReadWhiteSpaceAsCommas(force.InnerText);
                                                    if (!forcedata[2].Contains("Custom_GC_") && !forcedata[2].Contains("Era_"))
                                                    {
                                                        if (!factionsPresent.Contains(forcedata[0])) factionsPresent.Add(forcedata[0]);
                                                        owners.Add(forcedata[0]);
                                                        locations.Add(forcedata[1]);
                                                        types.Add(forcedata[2]);
                                                    }
                                                }
                                                entities.Conquests[i] = conq;
                                                entities.Conquests[i].forceOwner.Add(owners);
                                                entities.Conquests[i].forceLocation.Add(locations);
                                                entities.Conquests[i].forceType.Add(types);

                                                value = campaign.SelectSingleNode("descendant::Rebel_Story_Name");
                                                if (!(value is null))
                                                {
                                                    string plot = value.InnerText.Trim();
                                                    if (plot != "" && !entities.Conquests[i].StoryPlots.Contains(plot)) entities.Conquests[i].StoryPlots.Add(plot);
                                                }
                                                value = campaign.SelectSingleNode("descendant::Empire_Story_Name");
                                                if (!(value is null))
                                                {
                                                    string plot = value.InnerText.Trim();
                                                    if (plot != "" && !entities.Conquests[i].StoryPlots.Contains(plot)) entities.Conquests[i].StoryPlots.Add(plot);
                                                }
                                                value = campaign.SelectSingleNode("descendant::Underworld_Story_Name");
                                                if (!(value is null))
                                                {
                                                    string plot = value.InnerText.Trim();
                                                    if (plot != "" && !entities.Conquests[i].StoryPlots.Contains(plot)) entities.Conquests[i].StoryPlots.Add(plot);
                                                }
                                                value = campaign.SelectSingleNode("descendant::Story_Name");
                                                if (!(value is null))
                                                {
                                                    string[] plots = ReadWhiteSpaceAsCommas(value.InnerText);
                                                    for(int j = 1; j < plots.Length; j += 2)
                                                    {
                                                        string plot = plots[j];
                                                        if (plot != "" && !entities.Conquests[i].StoryPlots.Contains(plot)) entities.Conquests[i].StoryPlots.Add(plot);
                                                    }
                                                }
                                                addCampaign = false;
                                                break;
                                            }
                                            else
                                            {
                                                if (!conq.username.Contains("{"))
                                                {
                                                    conq.username = conq.username += " {" + FactionNameFromCode(conq.factionsPlayable[0], entities) + "}";
                                                    entities.Conquests[i] = conq;
                                                }
                                            }
                                        }
                                        //else break; //This can be restored if CCoGM handling changes, or it can be guaranteed that CCoGM versions are not in the middle of the normal versions
                                    }
                                    if (match && addCampaign)
                                    {
                                        username = username += " {" + FactionNameFromCode(faction, entities) + "}";
                                    }
                                }
                            }
                            if (addCampaign)
                            {
                                XmlNodeList values = campaign.SelectNodes("descendant::Starting_Forces");
                                List<string> owners = new List<string>();
                                List<string> locations = new List<string>();
                                List<string> types = new List<string>();

                                foreach (XmlNode force in values)
                                {
                                    string[] forcedata = ReadWhiteSpaceAsCommas(force.InnerText);
                                    if (!forcedata[2].Contains("Custom_GC_") && !forcedata[2].Contains("Era_"))
                                    {
                                        if (!factionsPresent.Contains(forcedata[0])) factionsPresent.Add(forcedata[0]);
                                        owners.Add(forcedata[0]);
                                        locations.Add(forcedata[1]);
                                        types.Add(forcedata[2]);
                                    }
                                }
                                forceOwner.Add(owners);
                                forceLocation.Add(locations);
                                forceType.Add(types);

                                value = campaign.SelectSingleNode("descendant::Rebel_Story_Name");
                                if (!(value is null))
                                {
                                    string plot = value.InnerText.Trim();
                                    if (plot != "") StoryPlots.Add(plot);
                                }
                                value = campaign.SelectSingleNode("descendant::Empire_Story_Name");
                                if (!(value is null))
                                {
                                    string plot = value.InnerText.Trim();
                                    if (plot != "") StoryPlots.Add(plot);
                                }
                                value = campaign.SelectSingleNode("descendant::Underworld_Story_Name");
                                if (!(value is null))
                                {
                                    string plot = value.InnerText.Trim();
                                    if (plot != "") StoryPlots.Add(plot);
                                }
                                value = campaign.SelectSingleNode("descendant::Story_Name");
                                if (!(value is null))
                                {
                                    string[] plots = ReadWhiteSpaceAsCommas(value.InnerText);
                                    for (int j = 1; j < plots.Length; j += 2)
                                    {
                                        string plot = plots[j];
                                        if (plot != "") StoryPlots.Add(plot);
                                    }
                                }
                            }
                        }
                        catch (Exception e)
                        {
                            entities.readerrors += "\n" + e.Message + " while parsing GC " + codename;
                        }
                        if (addCampaign)
                        {
                            List<planet> planetObjects = new List<planet>();
                            foreach (string planetname in planets)
                            {
                                if (!planetname.Contains("Galaxy_Core_Art_Model"))
                                {//todo benchmark a hash setup
                                    planet planet = entities.Planets.FirstOrDefault(s => String.Equals(s.codename, planetname, StringComparison.OrdinalIgnoreCase));
                                    if (!(planet.codename is null))
                                    {
                                        planetObjects.Add(planet);
                                    }
                                }
                            }

                            List<tradeRoute> traderouteObjects = new List<tradeRoute>();
                            foreach (string route in routes)
                            {
                                tradeRoute traderoute = entities.Routes.FirstOrDefault(s => s.name == route);
                                if (!(traderoute.name is null))
                                {
                                    traderouteObjects.Add(traderoute);
                                }
                            }

                            galacticConquest camp = new galacticConquest
                            {
                                codename = codename,
                                username = username,
                                filepath = getModFile(filename, entities),
                                factionsPlayable = new List<string> { faction },
                                campaignNames = new List<string> { codename },
                                campaign_set = set,
                                desc = Find_Text_Entry(desc, entities),
                                factionsPresent = factionsPresent,
                                planets = planets,
                                traderoutes = routes,
                                forceOwner = forceOwner,
                                forceLocation = forceLocation,
                                forceType = forceType,
                                Type = Type,
                                planetObjects = planetObjects,
                                traderouteObjects = traderouteObjects,
                                StoryPlots = StoryPlots,
                            };
                            entities.Conquests.Add(camp);
                        }
                    }
                }
            }
        }
    }

    public static void parseTradeRoutes(entities entities, bool log = false)
    {
        entities.Routes.Clear();
        XmlDocument trdoc = readModXmlOrMeg("XML\\TradeRouteFiles.xml", entities);
        if (log) loadlog("Opened XML\\TradeRouteFiles.xml");
        XmlNode trroot = trdoc.DocumentElement;

        XmlNodeList files = trroot.SelectNodes("*");

        foreach (XmlNode file in files)
        {
            if (!(file.LastChild is null))
            {
                if (log) loadlog("Reading " + file.LastChild.Value.Trim());
                XmlDocument doc = readModXmlOrMeg("XML\\" + file.LastChild.Value.Trim(), entities, log);
                if (log) loadlog("Read " + file.LastChild.Value.Trim());

                XmlNode root = doc.DocumentElement;
                if (root is null) continue; //Skip files that don't exist
                XmlNodeList routes = root.SelectNodes("descendant::TradeRoute");

                foreach (XmlNode route in routes)
                {
                    string name = route.Attributes[0].Value;
                    if (log) loadlog("\tReading route " + name);
                    string[] planets = new string[2];
                    System.Xml.XmlNode value = route.SelectSingleNode("descendant::Point_A");
                    if (!(value is null))
                    {
                        planets[0] = value.LastChild.Value.Trim();
                        if (log) loadlog("\t\tPlanet A is " + planets[0]);
                    }
                    value = route.SelectSingleNode("descendant::Point_B");
                    if (!(value is null))
                    {
                        planets[1] = value.LastChild.Value.Trim();
                        if (log) loadlog("\t\tPlanet B is " + planets[0]);
                    }
                    tradeRoute tradeRoute = new tradeRoute
                    {
                        name = name,
                        planets = planets,
                    };
                    entities.Routes.Add(tradeRoute);
                }
            }
        }


    }

    public static void parseHighlights(entities entities)
    {
        entities.highlights.Clear();
        XmlDocument hldoc = readModXmlOrMeg("XML\\SHADOWBLOBMATERIALS.xml", entities);
        XmlNode hlroot = hldoc.DocumentElement;

        XmlNodeList hldata = hlroot.SelectNodes("*");

        foreach (XmlNode hldat in hldata)
        {
            string name = hldat.Attributes[0].Value;
            string texture = "";
            System.Xml.XmlNode value = hldat.SelectSingleNode("descendant::Texture_Name");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    texture = value.LastChild.Value.Trim();
                }
            }
            string texture2 = "";
            value = hldat.SelectSingleNode("descendant::Texture_Name_2");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    texture2 = value.LastChild.Value.Trim();
                }
            }
            string rendermode = "";
            value = hldat.SelectSingleNode("descendant::Render_Mode");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    rendermode = value.LastChild.Value.Trim();
                }
            }
            string shader = "";
            value = hldat.SelectSingleNode("descendant::Shader_Name");
            if (!(value is null))
            {
                if (!(value.LastChild is null))
                {
                    shader = value.LastChild.Value.Trim();
                }
            }
            highlight hilite = new highlight
            {
                name = name,
                texture = texture,
                texture2 = texture2,
                rendermode = rendermode,
                shader = shader,
            };
            entities.highlights.Add(hilite);
        }
    }

    public static void parseMovies(entities entities)
    {
        entities.movies.Clear();
        XmlDocument mvdoc = readModXmlOrMeg("XML\\Movies.xml", entities);
        XmlNode mvroot = mvdoc.DocumentElement;

        XmlNodeList mvdata = mvroot.SelectNodes("*");

        foreach (XmlNode mvdat in mvdata)
        {
            string name = mvdat.Attributes[0].Value;
            string file = "";
            System.Xml.XmlNode value = mvdat.SelectSingleNode("descendant::Movie_File");
            if (!(value is null))
            {
                if(!(value.LastChild is null))
                {
                    file = value.LastChild.Value.Trim();
                }
            }
            movieLoop movie = new movieLoop
            {
                name = name,
                file = file,
            };
            entities.movies.Add(movie);
        }
    }

    public static List<LuaLibrarySegment> GenericLuaPartialLibraryParse(string[] Library, int startline, int endline)
    {
        List<LuaLibrarySegment> corenne = new List<LuaLibrarySegment>();
        int nestedLevel = 0;
        int decrement = 0;
        for (int linenumber = startline; linenumber < endline; linenumber++)
        {
            string line = Library[linenumber];
            string nocomment = line;
            string comment = "";
            int comm = nocomment.IndexOf("--");
            if (comm >= 0)
            {
                nocomment = line.Substring(0, comm);
                comment = line.Substring(comm + 2, line.Length - comm - 3);
            }
            string temp = nocomment.Replace("\\\"", ((char)1).ToString());
            string reconstucted = "";
            string[] segs = temp.Split('"');
            for (int i = 0; i < segs.Length; i++)
            {
                if (i % 2 == 0) reconstucted += segs[i].Replace("\"", "").Replace("[", "").Replace("]", ""); //Need to handle the ["name"] syntax. " is unhelpful in the final string vars too
                else reconstucted += segs[i].Replace(',', (char)2).Replace('=', (char)3).Replace('{', (char)4).Replace('}', (char)5); //Temporarily replace values within a string so the remainder are consistenly control chars
            }

            segs = reconstucted.Split(',');
            foreach (string seg in segs)
            {
                nestedLevel += seg.Count(c => c == '{');
                decrement = seg.Count(c => c == '}');

                string trueseg = seg.Trim();
                if (trueseg.Length > 0 || decrement > 0) //ignore empty lines that still picked up indententation and empty splits when a line ends with a comma
                {
                    trueseg = trueseg.Replace("{", "").Replace("}", ""); //Need to keep functional braces so individual changes in nesting can be detected by as the happen rather than checking that things jumped as }, was skipped 
                    string variable = "";
                    string value = "";
                    string[] split = trueseg.Replace(((char)1).ToString(), "\\\"").Replace((char)2, ',').Replace((char)4, '{').Replace((char)5, '}').Split('=');
                    if (split.Length > 1)
                    {
                        variable = split[0].Trim();
                        value = split[1].Trim().Replace((char)3, '=');
                    }
                    else value = split[0].Trim();
                    LuaLibrarySegment segment = new LuaLibrarySegment
                    {
                        nesting = nestedLevel,
                        decrement = decrement,
                        linenumber = linenumber,
                        fullLine = nocomment,
                        comment = comment,
                        segment = trueseg,
                        variable = variable,
                        value = value,
                    };
                    corenne.Add(segment);
                }
                nestedLevel -= decrement;
            }
        }
        return corenne;
    }

    public static List<LuaLibrarySegment> GenericLuaLibraryParse(string CorePath, entities entities)
    {
        List<LuaLibrarySegment> corenne = new List<LuaLibrarySegment>();
        string path = getModFile("Scripts\\Library\\FavourRewards.lua", entities);
        if (path != "") //fail return for getModFile
        {
            string[] Lib = File.ReadAllLines(path);
            corenne = GenericLuaPartialLibraryParse(Lib, 0, Lib.Length);
        }

        return corenne;
    }

    public static string UsernameFromUnitname(string unitname, entities entities)
    {
        string corenne = unitname;
        unit unit = Entities_ObjectsFirstOrDefault(unitname, entities);
        if (!(unit.unitname is null)) return unit.username;
        return corenne;
    }

    public static unit Entities_ObjectsFirstOrDefault(string unitname, entities entities)
    {
        if(entities.objecthashes.Count == 0) entities.objecthashes = setUnitHashes(entities.objects);
        int index = LookupUntemplateID(unitname);
        if (index < entities.objecthashes.Count)
        {
            foreach (int cachedindex in entities.objecthashes[index])
            {
                unit unidad2 = entities.objects[cachedindex];
                if (String.Equals(unidad2.unitname, unitname, StringComparison.OrdinalIgnoreCase)) return unidad2;
            }
        }
        return new unit(); ;
    }

    public static unit FindUnitAddFakeAffils(string unitname, string faction, entities entities)
    {
        int id = entities.spaceHeroes.FindIndex(s => String.Equals(s.unitname, unitname, StringComparison.OrdinalIgnoreCase));
        unit unit = new unit();
        if (id >= 0)
        {
            unit = entities.spaceHeroes[id];
            unit.fake_affiliations.Add(faction);
            entities.spaceHeroes[id] = unit;
        }
        else
        {
            unit = Entities_ObjectsFirstOrDefault(unitname, entities);
        }
        return unit;
    }

    public static void parseGovernment(entities entities)
    {
        //todo read Custom lib for fake affiliations
        entities.FavorTracks.Clear();

        List <LuaLibrarySegment> FavorLib = GenericLuaLibraryParse("Scripts\\Library\\FavourRewards.lua", entities);
        FavorTrack Track = new FavorTrack();
        Track.supports = new List<FavorSupport>();
        Track.buildables = new List<FavorBuildable>();
        Track.spawns = new List<FavorSpawn>();
        FavorSupport support = new FavorSupport();
        FavorBuildable buildable = new FavorBuildable();
        FavorSpawn spawn = new FavorSpawn();
        bool supportmode = false;
        bool buildablemode = false;
        bool spawnmode = false;
        int oldnest = 0;
        
        foreach (LuaLibrarySegment segment in FavorLib)
        {
            int nest = segment.nesting - segment.decrement; //the original logic was set up before decrements. Could fix more consistently, but this works
            if (nest == 2 && oldnest == 3)
            {
                entities.FavorTracks.Add(Track);
                Track = new FavorTrack();
                Track.supports = new List<FavorSupport>();
                Track.buildables = new List<FavorBuildable>();
                Track.spawns = new List<FavorSpawn>();
            }
            if (nest == 3 && oldnest == 2)
            {
                Track.integratee = segment.variable;
            }
            if (segment.variable == "faction_name")
            {
                Track.faction = segment.value;
            }
            else if (segment.variable == "favour_rename")
            {
                Track.rename = segment.value;
            }
            else if (nest == 3 && segment.variable == "integrates")
            {
                Track.integrates = segment.value == "true";
            }
            else if (nest == 4 && segment.variable == "integration_speech")
            {
                Track.integrateSpeech = segment.value;
            }
            else if (nest == 3 && segment.variable == "name")
            {
                Track.name = segment.value;
            }
            else if (nest == 3 && segment.variable == "max_value")
            {
                int.TryParse(segment.value, out Track.maxFavor);
            }
            else if (supportmode)
            {
                if (nest == 3) supportmode = false;
                else if (segment.variable == "name")
                {
                    support.unit = segment.value;
                    unit unit = Entities_ObjectsFirstOrDefault(support.unit, entities);
                    if (unit.unitname is null)
                    {
                        support.username = support.unit;
                        support.desc = "";
                    }
                    else
                    {
                        support.username = unit.username;
                        support.desc = unit.tooltip;
                    }
                    
                }
                else if (segment.variable == "value")
                {
                     int.TryParse(segment.value, out support.value);
                }
                else if (segment.variable == "locks")
                {
                    support.locks = segment.value == "true";
                }

                if (nest == 4 && oldnest == 5)
                {
                    Track.supports.Add(support);
                    support = new FavorSupport();
                }
            }
            else if (segment.variable == "support_buildables")
            {
                supportmode = true;
            }
            else if (buildablemode)
            {
                if (nest == 3) buildablemode = false;
                else if (segment.variable == "unit")
                {
                    buildable.unit = segment.value;
                    buildable.username = UsernameFromUnitname(segment.value, entities);
                }
                else if (segment.variable == "threshold")
                {
                    int.TryParse(segment.value, out buildable.threshold);
                }
                else if (segment.variable == "tag")
                {
                    buildable.tag = segment.value;
                }

                if (nest == 4 && oldnest == 5)
                {
                    Track.buildables.Add(buildable);
                    buildable = new FavorBuildable();
                }
            }
            else if (segment.variable == "reward_list")
            {
                buildablemode = true;
            }
            else if (spawnmode)
            {
                if (nest == 3) spawnmode = false;
                else if (segment.value == "" && segment.variable != "")
                {
                    string faction = ""; //Convert uppercase to normally used capitalization
                    foreach(faction fac in entities.factions)
                    {
                        if(String.Equals(fac.codename, Track.faction, StringComparison.OrdinalIgnoreCase))
                        {
                            faction = fac.codename;
                            break;
                        }
                    }
                    spawn.unit = segment.variable;
                    unit unit = FindUnitAddFakeAffils(spawn.unit, faction, entities);
                    if (unit.unitname is null) spawn.username = spawn.unit;
                    else spawn.username = unit.username;
                }
                else if (segment.variable == "threshold")
                {
                    int.TryParse(segment.value, out spawn.threshold);
                }
                else if (segment.variable == "tag")
                {
                    spawn.tag = segment.value;
                }

                if (nest == 4 && oldnest == 5)
                {
                    Track.spawns.Add(spawn);
                    spawn = new FavorSpawn();
                }
            }
            else if (segment.variable == "spawned_rewards")
            {
                spawnmode = true;
            }

            oldnest = nest;
        }

        entities.CommandStaffs.Clear();
        string cmd = getModFile("Scripts\\Library\\eawx-plugins\\republic-heroes\\RepublicHeroes.lua",entities);
        if(cmd != "")
        {
            string[] cmdscript = File.ReadAllLines(cmd);
            int cmdstart = 0;
            int cdmend = 0;
            for (int linenum = 0; linenum < cmdscript.Length; linenum++)
            {
                string line = cmdscript[linenum];
                if (line.Contains(":subscribe") || line.Contains("self.library")) cmdstart = linenum; //skip the headers, skipping .library syncs the indents of a rework within the 3.5 cycle
                if (line.Contains("fighter_assigns") || line.Contains("function") && !line.Contains("herokilled_finished_event"))
                {
                    cdmend = linenum;
                    break;
                }
            }
            List<LuaLibrarySegment> cmdlib = GenericLuaPartialLibraryParse(cmdscript, cmdstart + 1, cdmend);
            oldnest = 0;
            int liststate = 0;
            CommandStaff staff = new CommandStaff();
            staff.staff = new List<CommandStaffer>();
            CommandStaffer staffer = new CommandStaffer();
            staffer.forms = new List<unit>();
            staffer.enable = new List<string>();
            staffer.disable = new List<string>();
            List<string> avails = new List<string>();
            bool availmode = false;

            foreach (LuaLibrarySegment segment in cmdlib)
            {
                if ((oldnest) == 0 && segment.nesting == 1)
                {
                    if (staff.staff.Count > 0)
                    {
                        for (int i = 0; i < staff.staff.Count; i++)
                        {
                            CommandStaffer staf = staff.staff[i];
                            if (avails.Contains(staf.tag))
                            {
                                staf.enable.Add("Default");
                                staff.staff[i] = staf;
                            }
                            if (staff.faction != "")
                            {
                                foreach (unit form in staf.forms) FindUnitAddFakeAffils(form.unitname, staff.faction, entities); //There is no guarantee faction is defined when forms are originally found
                            }
                        }
                        entities.CommandStaffs.Add(staff);
                        staff = new CommandStaff();
                        staff.staff = new List<CommandStaffer>();
                    }
                    staff.name = segment.variable;
                }
                else if (segment.variable == "total_slots") int.TryParse(segment.value, out staff.total_slots);
                else if (segment.variable == "vacant_limit") int.TryParse(segment.value, out staff.vacant_limit);
                else if (segment.variable == "active_player")
                {
                    staff.faction = segment.value.Replace("Find_Player(", "").Replace(")", "");
                }
                else if (segment.variable == "extra_name") staff.extra = Entities_ObjectsFirstOrDefault(segment.value, entities);
                else if (segment.variable == "random_name") staff.random = Entities_ObjectsFirstOrDefault(segment.value, entities);
                else if ((liststate == 1 || liststate == 3) && segment.nesting == 4)
                {
                    if (!segment.value.Contains("_RETIRE"))
                    {
                        unit unit = Entities_ObjectsFirstOrDefault(segment.value, entities);
                        if (String.Equals(unit.unitname, segment.value, StringComparison.OrdinalIgnoreCase))
                        {
                            unit.sortstring = unit.unitname;
                            staffer.forms.Add(unit);
                        }
                    }
                }
                else if (liststate == 1 && segment.nesting == 3) liststate = 2;
                else if (segment.nesting == 4 && segment.variable == "Companies")
                {
                    liststate = 3;
                    staffer.forms.Clear(); //ignore units if companies are defined later
                }
                else if (segment.nesting == 3 && liststate == 0)
                {
                    staffer.tag = segment.variable;
                    liststate = 1;
                    staffer.assign = Entities_ObjectsFirstOrDefault(segment.value, entities);
                }
                if (liststate > 0 && (segment.nesting - segment.decrement) == 2)
                {
                    liststate = 0;
                    staff.staff.Add(staffer);
                    staffer = new CommandStaffer();
                    staffer.forms = new List<unit>();
                    staffer.enable = new List<string>();
                    staffer.disable = new List<string>();
                }
                else if (segment.variable == "available_list")
                {
                    if (segment.value != "") avails.Add(segment.value);
                    availmode = true;
                }
                if (availmode)
                {
                    if ((segment.nesting - segment.decrement) == 1) availmode = false;
                    else if (segment.value != "") avails.Add(segment.value);
                }

                oldnest = segment.nesting - segment.decrement; //} cannot apply to the contents of a segment itself, but does apply to the next one
            }
            if (entities.CommandStaffs[entities.CommandStaffs.Count - 1].name != staff.name) entities.CommandStaffs.Add(staff); //The last one listed may not be picked up by the check condition

            string functionname = "";
            bool initmode = false;
            string techlevel = "";
            for (int linenum = cdmend; linenum < cmdscript.Length; linenum++)
            {
                string line = cmdscript[linenum];
                if (line.Contains("function"))
                {
                    int startindex = line.IndexOf(':');
                    if (startindex < 0) startindex = line.IndexOf(' ');
                    startindex++;
                    int endex = line.IndexOf('(');
                    if (endex < 0) endex = line.Length - 1;
                    functionname = line.Substring(startindex, endex - startindex);
                    initmode = false;
                    techlevel = "";
                }
                if (line.Contains("init_hero_system"))
                {
                    initmode = true;
                }
                if (initmode)
                {
                    if (line.Contains("tech_level") || line.Contains("Era_Transitions"))
                    {
                        int start = line.IndexOf("tech_level");
                        techlevel = " " + line.Substring(start, line.Length - start).Replace("then", "").TrimEnd();
                    }
                    if (line.Contains("current_year"))
                    {
                        int start = line.IndexOf("current_year");
                        techlevel = " " + line.Substring(start, line.Length - start).Replace("then", "").TrimEnd();
                    }
                    if (line.Contains("end")) techlevel = "";
                }
                if (line.Contains("new_era_number"))
                {
                    int start = line.IndexOf("new_era_number");
                    techlevel = " " + line.Substring(start, line.Length - start).Replace("then", "").TrimEnd();
                }
                if (line.Contains("Handle_Hero_Add"))
                {
                    foreach (CommandStaff command in entities.CommandStaffs)
                    {
                        if (line.Contains(command.name))
                        {
                            for (int i = 0; i < command.staff.Count; i++)
                            {
                                CommandStaffer staf = command.staff[i];
                                if (line.Contains(staf.tag))
                                {
                                    string condition = functionname;
                                    if (techlevel != "") condition += techlevel;
                                    staf.enable.Add(condition);
                                    command.staff[i] = staf;
                                }
                            }
                        }
                    }
                }
                if (line.Contains("Handle_Hero_Exit"))
                {
                    foreach (CommandStaff command in entities.CommandStaffs)
                    {
                        if (line.Contains(command.name))
                        {
                            for (int i = 0; i < command.staff.Count; i++)
                            {
                                CommandStaffer staf = command.staff[i];
                                if (line.Contains(staf.tag))
                                {
                                    string condition = functionname;
                                    if (techlevel != "") condition += techlevel;
                                    staf.disable.Add(condition);
                                    command.staff[i] = staf;
                                }
                            }
                        }
                    }
                }
            }
        }

        bool visible = true;
    }

    public static List<quantizedObject> quantizedAdd(List<quantizedObject> l, quantizedObject q)
    {
        for(int i = 0; i < l.Count; i++)
        {
            if (quantizedequality(l[i], q))
            {
                quantizedObject q2 = l[i];
                q2.quantity += q.quantity;
                l[i] = q2;
                return l;
            }
        }
        l.Add(q);
        return l;
    }

    static bool quantizedequality(quantizedObject q1, quantizedObject q2)
    {
        if (q1.codename != q2.codename) return false;
        if (q1.username != q2.username) return false;
        return true;
    }

    public static bool hpEquality(hardpoint hp1, hardpoint hp2) //all but name and quantity
    {
        if (hp1.projectile != hp2.projectile) return false;
        if (hp1.damageType != hp2.damageType) return false;
        if (hp1.targetable != hp2.targetable) return false;
        if (hp1.hpType != hp2.hpType) return false;
        if (hp1.hp != hp2.hp) return false;
        if (hp1.damageAmount != hp2.damageAmount) return false;
        if (hp1.blastRadius != hp2.blastRadius) return false;
        if (hp1.recharge != hp2.recharge) return false;
        if (hp1.pulseCount != hp2.pulseCount) return false;
        if (hp1.pulseDelay != hp2.pulseDelay) return false;
        if (hp1.fullsalvomod != hp2.fullsalvomod) return false;
        //if (hp1.coneWidth != hp2.coneWidth) return false; //This is a pretty bad reason to split
        //if (hp1.coneHeight != hp2.coneHeight) return false;
        if (hp1.range != hp2.range) return false;
        if (hp1.inaccuracyTypes is null)
        {
            if (!(hp2.inaccuracyTypes is null)) return false;
        }
        else
        {
            if (hp1.inaccuracyTypes.Count != hp2.inaccuracyTypes.Count) return false;
            for (int i = 0; i < hp1.inaccuracyTypes.Count; i++)
            {
                if (hp1.inaccuracyTypes[i] != hp2.inaccuracyTypes[i]) return false;
            }
            if (hp1.inaccuracyAmounts.Count != hp2.inaccuracyAmounts.Count) return false;
            for (int i = 0; i < hp1.inaccuracyAmounts.Count; i++)
            {
                if (hp1.inaccuracyAmounts[i] != hp2.inaccuracyAmounts[i]) return false;
            }
        }

        return true;
    }

    public static int LookupUntemplateID(string unitname)//Technically this is a hash. Perhaps there's a better option
    {
        string lower = unitname.ToLower();
        int sum = 0;
        foreach (char letter in lower)
        {
            sum += (int)letter;
        }
        return sum % 3000; // - unitname.Length * (int)' ' used to do this to keep the overall array size down, but a modulo works much better at capping overall size. Does cause a few more more hash collisions
    }

    public static List<List<int>> setUnitHashes(List<unit> units)
    {
        List<List<int>> lookuptable = new List<List<int>>();
        for (int i = 0; i < units.Count; i++)
        {
            int index = LookupUntemplateID(units[i].unitname);
            if (lookuptable.Count <= index)
            {
                for (int j = lookuptable.Count; j <= index; j++) lookuptable.Add(new List<int>());
            }
            lookuptable[index].Add(i);
        }

        return lookuptable;
    }

    public static void untemplate(entities entities)
    {
        entities.objecthashes = setUnitHashes(entities.objects);
        bool needs_templates = true;
        while (needs_templates)
        {
            needs_templates = false;
            for (int i = 0; i < entities.objects.Count; i++)
            {
                unit unidad = entities.objects[i];
                /*if (unidad.unitname == "T4A_Company") //parse debug
                {
                    bool visible = false;
                }*/
                if (unidad.variantof != "")
                {
                    int index = LookupUntemplateID(entities.objects[i].variantof);
                    if(index < entities.objecthashes.Count)
                    {
                        foreach (int cachedindex in entities.objecthashes[index]) //(unit unidad2 in entities.objects)
                        {
                            unit unidad2 = entities.objects[cachedindex];
                            if (String.Equals(unidad2.unitname, unidad.variantof, StringComparison.OrdinalIgnoreCase))
                            {
                                if (unidad.affiliations.Count == 0) unidad.affiliations = unidad2.affiliations;
                                if (unidad.companyunits.Count == 0) unidad.companyunits = unidad2.companyunits;
                                if (unidad.categories.Count == 0) unidad.categories = unidad2.categories;
                                if (unidad.flags.Count == 0) unidad.flags = unidad2.flags;
                                if (unidad.Hardpoints.Length == 0) unidad.Hardpoints = unidad2.Hardpoints;
                                if (unidad.behaviors.Count == 0) unidad.behaviors = unidad2.behaviors;
                                if (unidad.modebehaviors.Count == 0) unidad.modebehaviors = unidad2.modebehaviors;
                                if (unidad.pop < 0)
                                {
                                    unidad.pop = unidad2.pop;
                                    unidad.pop_baseID = unidad2.pop_baseID + 1; //Default is -1. Either 0, the first variant in the chain (will be ovewritten if unidad2 is not the ultimate source), or one up from whereever it was
                                                                                //Not knowing where you are beforehand does mean things that are never defined claim to be defined by the first link in the chain
                                                                                //Adjusted in the postprocessing loop
                                }
                                if (unidad.cost < 0)
                                {
                                    unidad.cost = unidad2.cost;
                                    unidad.cost_baseID = unidad2.cost_baseID + 1;
                                }
                                if (unidad.buildtime < 0)
                                {
                                    unidad.buildtime = unidad2.buildtime;
                                    unidad.buildtime_baseID = unidad2.buildtime_baseID + 1;
                                }
                                if (unidad.skirmcost < 0)
                                {
                                    unidad.skirmcost = unidad2.skirmcost;
                                    unidad.skirmcost_baseID = unidad2.skirmcost_baseID + 1;
                                }
                                if (unidad.skirmbuildtime < 0)
                                {
                                    unidad.skirmbuildtime = unidad2.skirmbuildtime;
                                    unidad.skirmbuildtime_baseID = unidad2.skirmbuildtime_baseID + 1;
                                }
                                if (unidad.techlevel < 0) unidad.techlevel = unidad2.techlevel;
                                if (unidad.locked < 0) unidad.locked = unidad2.locked;
                                if (unidad.reqstructures == null && unidad2.reqstructures != null)
                                {
                                    unidad.reqstructures = unidad2.reqstructures;
                                    unidad.reqtemplate = unidad2.unitname;
                                    unidad.reqfile = unidad2.datafile;
                                }
                                if (unidad.reqorbit == "") unidad.reqorbit = unidad2.reqorbit;
                                if (unidad.shield_type == "")
                                {
                                    unidad.shield_type = unidad2.shield_type;
                                    unidad.stype_baseID = unidad2.stype_baseID + 1;
                                }
                                if (unidad.armor_type == "")
                                {
                                    unidad.armor_type = unidad2.armor_type;
                                    unidad.atype_baseID = unidad2.atype_baseID + 1;
                                }
                                if (unidad.unitclass == "") unidad.unitclass = unidad2.unitclass;
                                if (unidad.planets.Length == 0) unidad.planets = unidad2.planets;
                                if (unidad.tooltip == "") unidad.tooltip = unidad2.tooltip;
                                if (unidad.username == "") unidad.username = unidad2.username;
                                if (unidad.icon == "") unidad.icon = unidad2.icon;
                                if (unidad.model == "") unidad.model = unidad2.model;
                                if (unidad.terrainMaps.Count == 0) unidad.terrainMaps = unidad2.terrainMaps;
                                if (!unidad.hero) unidad.hero = unidad2.hero; //todo might want an indeterminate ternary in theory, but a generic unit varianting off a hero should be rare
                                if (unidad.namedhero == 0) unidad.namedhero = unidad2.namedhero;
                                if (unidad.superweaponkiller == 0) unidad.superweaponkiller = unidad2.superweaponkiller;
                                if (string.IsNullOrEmpty(unidad.uniquespaceunit)) unidad.uniquespaceunit = unidad2.uniquespaceunit;
                                if (string.IsNullOrEmpty(unidad.uniquegroundunit)) unidad.uniquegroundunit = unidad2.uniquegroundunit;
                                if (unidad.BTS == "" && (unidad.hero == unidad2.hero)) unidad.BTS = unidad2.BTS; //BTS should not be inherited from units to heroes
                                if (unidad.bombingRunUnit == "") unidad.bombingRunUnit = unidad2.bombingRunUnit;
                                if (unidad.deathAnim == "") unidad.deathAnim = unidad2.deathAnim;
                                if (unidad.transport == "") unidad.transport = unidad2.transport;
                                if (unidad.locomotor_type == "") unidad.locomotor_type = unidad2.locomotor_type;
                                if (unidad.container == "") unidad.container = unidad2.container;
                                if (unidad.crew < 0)
                                {
                                    unidad.crew = unidad2.crew;
                                    unidad.crew_baseID = unidad2.crew_baseID + 1;
                                }
                                if (unidad.cp < 0)
                                {
                                    unidad.cp = unidad2.cp;
                                    unidad.cp_baseID = unidad2.cp_baseID + 1;
                                }
                                if (unidad.maintenance < 0)
                                {
                                    unidad.maintenance = unidad2.maintenance;
                                    unidad.maintenance_baseID = unidad2.maintenance_baseID + 1;
                                }
                                if (unidad.bounty < 0)
                                {
                                    unidad.bounty = unidad2.bounty;
                                    unidad.bounty_baseID = unidad2.bounty_baseID + 1;
                                }
                                if (unidad.shield < 0)
                                {
                                    unidad.shield = unidad2.shield;
                                    unidad.shield_baseID = unidad2.shield_baseID + 1;
                                }
                                if (unidad.regen < 0)
                                {
                                    unidad.regen = unidad2.regen;
                                    unidad.regen_baseID = unidad2.regen_baseID + 1;
                                }
                                if (unidad.hp < 0)
                                {
                                    unidad.hp = unidad2.hp;
                                    unidad.hp_baseID = unidad2.hp_baseID + 1;
                                }
                                if (unidad.gui_row < 0)
                                {
                                    unidad.gui_row = unidad2.gui_row;
                                    unidad.gui_row_baseID = unidad2.gui_row_baseID + 1;
                                }
                                if (unidad.limit_concurrent < -1) //-1 is a possible end result that denotes infinite to the game
                                {
                                    unidad.limit_concurrent = unidad2.limit_concurrent;
                                    unidad.concurrent_baseID = unidad2.concurrent_baseID + 1;
                                }
                                if (unidad.limit_lifetime < -1)
                                {
                                    unidad.limit_lifetime = unidad2.limit_lifetime;
                                    unidad.lifetime_baseID = unidad2.lifetime_baseID + 1;
                                }
                                if (unidad.limit_planet < -1)
                                {
                                    unidad.limit_planet = unidad2.limit_planet;
                                    unidad.planetlimit_baseID = unidad2.planetlimit_baseID + 1;
                                }
                                if (unidad.speed < 0)
                                {
                                    unidad.speed = unidad2.speed;
                                    unidad.speed_baseID = unidad2.speed_baseID + 1;
                                }
                                if (unidad.min_speed < 0)
                                {
                                    unidad.min_speed = unidad2.min_speed;
                                    unidad.min_speed_baseID = unidad2.min_speed_baseID + 1;
                                }
                                if (unidad.accel < 0)
                                {
                                    unidad.accel = unidad2.accel;
                                    unidad.accel_baseID = unidad2.accel_baseID + 1;
                                }
                                if (unidad.turn < 0)
                                {
                                    unidad.turn = unidad2.turn;
                                    unidad.turn_baseID = unidad2.turn_baseID + 1;
                                }
                                if (unidad.range < 0)
                                {
                                    unidad.range = unidad2.range;
                                    unidad.range_baseID = unidad2.range_baseID + 1;
                                }
                                if (unidad.percompany < 0) unidad.percompany = unidad2.percompany;
                                if (unidad.variantof == unidad2.variantof) //Circular references are bad. And this doesn't fix them
                                {
                                    MessageBox.Show("Circular reference for unit " + unidad.unitname + " in file " + unidad.datafile);
                                    unidad.variantof = "";
                                }
                                else
                                {
                                    unidad.variantof = unidad2.variantof;
                                    if (unidad2.variantof != "") needs_templates = true; //Another iteration required
                                }
                                if (unidad.garrison_slots < 0)
                                {
                                    unidad.garrison_slots = unidad2.garrison_slots;
                                    unidad.garrisonSlots_baseID = unidad2.garrisonSlots_baseID + 1;
                                }
                                if (unidad.garrison_value < 0)
                                {
                                    unidad.garrison_value = unidad2.garrison_value;
                                    unidad.garrisonValue_baseID = unidad2.garrisonValue_baseID + 1;
                                }
                                if (unidad.garrison_type == "")
                                {
                                    unidad.garrison_type = unidad2.garrison_type;
                                    unidad.garrisonType_baseID = unidad2.garrisonType_baseID + 1;
                                }
                                if (unidad.buildtime < 0)
                                {
                                    unidad.buildtime = unidad2.buildtime;
                                    unidad.buildtime_baseID = unidad2.buildtime_baseID + 1;
                                }
                                if (unidad.hyperspaceSpeed < 0)
                                {
                                    unidad.hyperspaceSpeed = unidad2.hyperspaceSpeed;
                                    unidad.hyperspaceSpeed_baseID = unidad2.hyperspaceSpeed_baseID + 1;
                                }
                                if (unidad2.nocalc) unidad.nocalc = true;
                                if (unidad.crew_efficiency < 0)
                                {
                                    unidad.crew_efficiency = unidad2.crew_efficiency;
                                    unidad.efficiency_baseID = unidad2.efficiency_baseID + 1;
                                }
                                if (unidad.length < 0)
                                {
                                    unidad.length = unidad2.length;
                                    unidad.length_baseID = unidad2.length_baseID + 1;
                                }
                                if (unidad.highlight == "")
                                {
                                    unidad.highlight = unidad2.highlight;
                                    unidad.highlight_baseID = unidad2.highlight_baseID + 1;
                                }
                                if (unidad.abilities.Count == 0)
                                {
                                    unidad.abilities = unidad2.abilities;
                                    unidad.ability_baseID = unidad2.ability_baseID + 1;
                                }
                                if (unidad.unitabilities.Count == 0)
                                {
                                    unidad.unitabilities = unidad2.unitabilities;
                                    unidad.unitability_baseID = unidad2.unitability_baseID + 1;
                                }
                                if (unidad.builtin.hpType is null) unidad.builtin = unidad2.builtin;
                                else {
                                    //Handle definitions of a builtin that partially inherit
                                    hardpoint newbiw = unidad.builtin;
                                    if (newbiw.projectile == null || newbiw.projectile == "") newbiw.projectile = unidad2.builtin.projectile;
                                    if (newbiw.pulseCount <= 0) newbiw.pulseCount = unidad2.builtin.pulseCount;
                                    if (newbiw.pulseDelay <= 0) newbiw.pulseDelay = unidad2.builtin.pulseDelay;
                                    if (newbiw.range <= 0) newbiw.range = unidad2.builtin.range;
                                    if (newbiw.pulseDelay <= 0) newbiw.pulseDelay = unidad2.builtin.pulseDelay;
                                    if (newbiw.range <= 0) newbiw.range = unidad2.builtin.range;
                                    if (newbiw.recharge <= 0) newbiw.recharge = unidad2.builtin.recharge;
                                    unidad.builtin = newbiw;
                                }
                                if (unidad.garrison.Count == 0) unidad.garrison = unidad2.garrison; //todo track id of variant in case editing of this field is someday enabled
                                for(int sfxid = 0; sfxid < unidad.BasicSFXEvents.Length; sfxid++)
                                {
                                    if (unidad.BasicSFXEvents[sfxid] == "")
                                    {
                                        unidad.BasicSFXEvents[sfxid] = unidad2.BasicSFXEvents[sfxid];
                                        unidad.BasicSFXEvents_baseID[sfxid] = unidad2.BasicSFXEvents_baseID[sfxid] + 1;
                                    }
                                }
                                for (int sfxid = 0; sfxid < unidad2.SFXEvent_Attack_Hardpoint.Count; sfxid++) //Since what should exist is unknown, check if the template has any hardpoint types the variant doesn't and inherit any such cases.
                                {//Note that null sounds are left intact so they prevent inheritance
                                    int unidad1id = unidad.SFXEvent_Attack_Hardpoint_Type.FindIndex(s => s == unidad2.SFXEvent_Attack_Hardpoint_Type[sfxid]);
                                    if (unidad1id < 0)
                                    {
                                        unidad.SFXEvent_Attack_Hardpoint.Add(unidad2.SFXEvent_Attack_Hardpoint[sfxid]);
                                        unidad.SFXEvent_Attack_Hardpoint_Type.Add(unidad2.SFXEvent_Attack_Hardpoint_Type[sfxid]);
                                        unidad.SFXEvent_Attack_Hardpoint_BaseID.Add(unidad2.SFXEvent_Attack_Hardpoint_BaseID[sfxid]+1);
                                    }
                                }
                                for (int sfxid = 0; sfxid < unidad2.SFXEvent_Hardpoint_Destroyed.Count; sfxid++)
                                {
                                    int unidad1id = unidad.SFXEvent_Hardpoint_Destroyed_Type.FindIndex(s => s == unidad2.SFXEvent_Hardpoint_Destroyed_Type[sfxid]);
                                    if (unidad1id < 0)
                                    {
                                        unidad.SFXEvent_Hardpoint_Destroyed.Add(unidad2.SFXEvent_Hardpoint_Destroyed[sfxid]);
                                        unidad.SFXEvent_Hardpoint_Destroyed_Type.Add(unidad2.SFXEvent_Hardpoint_Destroyed_Type[sfxid]);
                                        unidad.SFXEvent_Hardpoint_Destroyed_BaseID.Add(unidad2.SFXEvent_Hardpoint_Destroyed_BaseID[sfxid] + 1);
                                    }
                                }

                                entities.objects[i] = unidad;
                                break;
                            }
                        }
                    }
                }
            }
        }

        for (int i = 0; i < entities.objects.Count; i++)
        {
            unit unidad = entities.objects[i];
            if (unidad.reqstructures == null) unidad.reqstructures = "";
            if (unidad.locked < 0) unidad.locked = 0; //undefined evaluates to not locked
            unidad.structid = i;
            unidad.usernameID = unidad.username;
            unidad.username = Find_Text_Entry(unidad.username, entities);
            unidad.sortstring = unidad.username; //Default to no extra sort value display

            //can't create the variant chain in the main detemplating loop because the order is undefined:
            //a variant of a variant might inherit from the original template in two steps or from the midpoint that has already inherited
            if (unidad.variantbase != "")
            {
                string nextlink = unidad.variantbase;
                unidad.variantchain.Add(nextlink);
                bool needloop = true;
                while (needloop)
                {
                    needloop = false; //be optimistic about leaving until proven otherwise
                    for (int j = 0; j < entities.objects.Count; j++)
                    {
                        if (entities.objects[j].unitname == nextlink)
                        {
                            unit recurse = entities.objects[j];
                            if (recurse.variantchain.Count > 0)
                            {//if the unit's template already had its variant chain set, can simply copy it past the template
                                foreach (string link in recurse.variantchain) unidad.variantchain.Add(link);
                            }
                            else
                            {
                                if (recurse.variantbase != "")
                                {
                                    nextlink = recurse.variantbase;
                                    unidad.variantchain.Add(nextlink);
                                    needloop = true;
                                }
                            }
                            break;
                        }
                    }
                }
            }
            //Set values that are not defined to claim no definition instead of the base unit as a quirk of the process
            if (unidad.pop < 0) unidad.pop_baseID = -1;
            if (unidad.cost < 0) unidad.cost_baseID = -1;
            if (unidad.buildtime < 0) unidad.buildtime_baseID = -1;
            if (unidad.skirmcost < 0) unidad.skirmcost_baseID = -1;
            if (unidad.skirmbuildtime < 0) unidad.skirmbuildtime_baseID = -1;
            if (unidad.shield_type == "") unidad.stype_baseID = -1;
            if (unidad.armor_type == "") unidad.atype_baseID = -1;
            if (unidad.crew < 0) unidad.crew_baseID = -1;
            if (unidad.shield < 0) unidad.shield_baseID = -1;
            if (unidad.regen < 0) unidad.regen_baseID = -1;
            if (unidad.hp < 0) unidad.hp_baseID = -1;
            if (unidad.cp < 0) unidad.cp_baseID = -1;
            if (unidad.maintenance < 0) unidad.maintenance_baseID = -1;
            if (unidad.gui_row < 0) unidad.gui_row_baseID = -1;
            if (unidad.limit_concurrent < 0) unidad.concurrent_baseID = -1;
            if (unidad.planetlimit_baseID < 0) unidad.planetlimit_baseID = -1;
            if (unidad.limit_lifetime < 0) unidad.lifetime_baseID = -1;
            if (unidad.speed < 0) unidad.speed_baseID = -1;
            if (unidad.min_speed < 0) unidad.min_speed_baseID = -1;
            if (unidad.accel < 0) unidad.accel_baseID = -1;
            if (unidad.turn < 0) unidad.turn_baseID = -1;
            if (unidad.range < 0) unidad.range_baseID = -1;
            if (unidad.garrison_slots < 0) unidad.garrisonSlots_baseID = -1;
            if (unidad.garrison_type == "") unidad.garrisonType_baseID = -1;
            if (unidad.garrison_value < 0) unidad.garrisonValue_baseID = -1;
            if (unidad.hyperspaceSpeed < 0) unidad.hyperspaceSpeed_baseID = -1;
            if (unidad.length < 0) unidad.length_baseID = -1;
            if (unidad.crew_efficiency < 0)
            {
                unidad.efficiency_baseID = -1;
                unidad.crew_efficiency = 1; //-1 to account for inheritance, but undefined is the base case of 1
            }
            if (unidad.bounty < 0) unidad.bounty_baseID = -1;
            if (unidad.highlight == "") unidad.highlight_baseID = -1;
            if (unidad.abilities.Count == 0) unidad.ability_baseID = -1;
            if (unidad.unitabilities.Count == 0) unidad.unitability_baseID = -1;
            for (int sfxid = 0; sfxid < unidad.BasicSFXEvents.Length; sfxid++)
            {
                if (unidad.BasicSFXEvents[sfxid] == "") unidad.BasicSFXEvents_baseID[sfxid] = -1;
            }

            unidad.targetablehps = false;
            List<hardpoint> hps = new List<hardpoint>();
            unidad.consolidatedhps = consolidateHardpoints(unidad, hps);
            int hphp = gethphp(unidad.consolidatedhps);
            unidad.targetablehps = hphp > -1;
            if (unidad.targetablehps && hphp != unidad.hp)
            {
                unidad.hpfail = true;
            }

            if (unidad.terrainMaps.Count > 0)
            {
                List<string> newmaps = new List<string>();
                if (unidad.terrainMaps.Count > 1)
                {
                    for (int j = 0; j + 1 < unidad.terrainMaps.Count; j += 2)
                    {
                        if (!String.Equals(unidad.terrainMaps[j + 1], unidad.model, StringComparison.OrdinalIgnoreCase))//unidad.terrainMaps[j + 1].ToLower() != unidad.model.ToLower())
                        {
                            newmaps.Add(unidad.terrainMaps[j]);
                        }
                    }
                }
                unidad.terrainMaps = newmaps;
            }

            if (unidad.reqstructures.Contains("Non_Capital_Category_Dummy")) unidad.level = 1;
            else if (unidad.reqstructures.Contains("Heavy_Frigate_Category_Dummy")) unidad.level = 2;
            else if (unidad.reqstructures.Contains("Capital_Category_Dummy")) unidad.level = 3;
            else if (unidad.reqstructures.Contains("Dreadnought_Category_Dummy")) unidad.level = 4;
           
            if (unidad.reqstructures.Contains("INFLUENCE_"))
            {
                int temp = 0;
                if (unidad.reqstructures.Contains("ONE")) temp = 1;
                else if (unidad.reqstructures.Contains("TWO")) temp = 2;
                else if (unidad.reqstructures.Contains("THREE")) temp = 3;
                else if (unidad.reqstructures.Contains("FOUR")) temp = 4;
                else if (unidad.reqstructures.Contains("FIVE")) temp = 5;
                else if (unidad.reqstructures.Contains("SIX")) temp = 6;
                else if (unidad.reqstructures.Contains("SEVEN")) temp = 7;
                else if (unidad.reqstructures.Contains("EIGHT")) temp = 8;
                else if (unidad.reqstructures.Contains("NINE")) temp = 9;
                else if (unidad.reqstructures.Contains("TEN")) temp = 10;
                if (unidad.influence <= 0 || unidad.influence > temp) unidad.influence = temp;
            }

            if (unidad.behaviors.Contains("FIGHTER_LOCOMOTOR") || unidad.modebehaviors.Contains("FIGHTER_LOCOMOTOR"))
            {
                if(unidad.categories.Contains("Gunship")) unidad.fightermode = fightermode.gunship;
                else if(unidad.bombingRunUnit != "") unidad.fightermode = fightermode.bomber;
                else unidad.fightermode = fightermode.fighter;
            }
            else unidad.fightermode = fightermode.not;

            entities.objects[i] = unidad;
        }
    }

    public static int gethphp(List<hardpoint> hps)
    {
        bool target = false;
        float hphp = 0;
        foreach (hardpoint hp in hps)
        {
            if (hp.targetable)
            {
                target = true;
                hphp += hp.hp * hp.quantity;
            }
        }
        if (!target) return -1;
        return (int)hphp;
    }

    public static void getSpecUnitLists(unit hero, List<string> specs, entities entities)
    {
        for (int i = 0; i <specs.Count; i++)
        {
            string spec = specs[i];
            if (hero.tooltip.Contains(spec))
            {
                foreach (ability able in hero.abilities)
                {
                    if (able.name.Contains("Specialist_Combat"))
                    {
                        string unitlist = SerializeStringArray(able.applicable_types);
                        string name = able.name.Split('_')[0];
                        string[] split = spec.Split('_');
                        string subname = split[split.Length - 1];
                        if (split.Length == 1) subname = null;
                        Specialization special = new Specialization { name = name, textID = spec, categories = "", units = unitlist, subname = subname};
                        entities.Specializations.Add(special);
                        specs.Remove(spec);
                    }
                }
            }
        }
        
    }

    public static bool isStructure(unit entity)
    {
        return entity.behaviors.Contains("DUMMY_GROUND_STRUCTURE") || entity.modebehaviors.Contains("DUMMY_GROUND_STRUCTURE");
    }

    public static bool isSpaceStructure(unit entity)
    {
        return (entity.behaviors.Contains("DUMMY_ORBITAL_STRUCTURE") || entity.modebehaviors.Contains("DUMMY_ORBITAL_STRUCTURE")) && (entity.elementName != "W_DummyStructure" || entity.elementName != "MiscObject");
    }

    public static bool isSpaceUnit(unit entity)
    {
        return entity.fightermode == fightermode.gunship || entity.behaviors.Contains("SIMPLE_SPACE_LOCOMOTOR") || entity.modebehaviors.Contains("SIMPLE_SPACE_LOCOMOTOR");
    }

    public static bool isFighter(unit entity)
    {
        return (int)entity.fightermode > 0 || entity.behaviors.Contains("DUMMY_SPACE_FIGHTER_SQUADRON") || entity.modebehaviors.Contains("DUMMY_SPACE_FIGHTER_SQUADRON");
    }

    public static bool isContainer(unit entity)
    {
        return entity.behaviors.Contains("LAND_TEAM_CONTAINER_LOCOMOTOR") || entity.modebehaviors.Contains("LAND_TEAM_CONTAINER_LOCOMOTOR") || entity.behaviors.Contains("TEAM_LOCOMOTOR") || entity.modebehaviors.Contains("TEAM_LOCOMOTOR");
    }

    public static bool isGroundUnit(unit entity)
    {
        return entity.companyunits.Count == 0 && entity.behaviors.Contains("WALK_LOCOMOTOR") || entity.behaviors.Contains("LAND_TEAM_INFANTRY_LOCOMOTOR") || entity.behaviors.Contains("FLYING_LOCOMOTOR") || entity.modebehaviors.Contains("WALK_LOCOMOTOR") || entity.modebehaviors.Contains("LAND_TEAM_INFANTRY_LOCOMOTOR") || entity.modebehaviors.Contains("FLYING_LOCOMOTOR") || entity.categories.Contains("NonCombatHero");
    }

    public static void categorizeObjects(entities entities)
    {
        entities.spaceUnits.Clear();
        entities.groundCompanies.Clear();
        entities.groundUnits.Clear();
        entities.spaceHeroes.Clear();
        entities.heroCompanies.Clear();
        entities.groundHeroes.Clear();
        entities.structures.Clear();
        entities.containers.Clear();

        List<string> UnitSpecs = new List<string> { "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_ARTILLERY", "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_WALKER", "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_SUBGROUP_LEADER_MANDO", "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_SUBGROUP_LEADER_GARWIAN", "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_SUBGROUP_LEADER_PAATAATUS", "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_SUBGROUP_LEADER_PACCOSH" };

        bool parsearmor = false;
        if (entities.GroundArmors.Count == 0 && entities.SpaceArmors.Count == 0) parsearmor = true; //todo redo matrix once values are found

        foreach (unit entity in entities.objects) //I love consistency!
        {
            if (!IsHiddenObject(entity))
            {
                if (isStructure(entity))
                {
                    entities.structures.Add(entity);
                    if (parsearmor)
                    {
                        if (entity.armor_type != "" && !entities.GroundArmors.Contains(entity.armor_type)) entities.GroundArmors.Add(entity.armor_type);
                        if (entity.shield_type != "" && !entities.GroundShields.Contains(entity.shield_type)) entities.GroundShields.Add(entity.shield_type);
                        foreach (hardpoint hp in entity.consolidatedhps)
                        {
                            if (!(hp.damageType is null) && hp.damageType != "" && !entities.GroundDamageTypes.Contains(hp.damageType)) entities.GroundDamageTypes.Add(hp.damageType);
                        }
                    }
                    foreach(string cat in entity.categories)
                    {
                        if (cat != "" && !entities.GroundCategories.Contains(cat)) entities.GroundCategories.Add(cat);
                    }
                }
                else if (isSpaceStructure(entity))
                {
                    entities.spaceStructures.Add(entity);
                    if (parsearmor)
                    {
                        if (entity.armor_type != "" && !entities.SpaceArmors.Contains(entity.armor_type)) entities.SpaceArmors.Add(entity.armor_type);
                        if (entity.shield_type != "" && !entities.SpaceShields.Contains(entity.shield_type)) entities.SpaceShields.Add(entity.shield_type);
                        foreach (hardpoint hp in entity.consolidatedhps)
                        {
                            if (!(hp.damageType is null) && hp.damageType != "" && !entities.SpaceDamageTypes.Contains(hp.damageType)) entities.SpaceDamageTypes.Add(hp.damageType);
                        }
                    }
                    foreach (string cat in entity.categories)
                    {
                        if (cat != "" && !entities.SpaceCategories.Contains(cat)) entities.SpaceCategories.Add(cat);
                    }
                }
                else if (isSpaceUnit(entity))
                {
                    if (entity.hero)
                    {
                        entities.spaceHeroes.Add(entity);
                        getSpecUnitLists(entity, UnitSpecs, entities);
                    }
                    else entities.spaceUnits.Add(entity);

                    if (parsearmor)
                    {
                        if (entity.armor_type != "" && !entities.SpaceArmors.Contains(entity.armor_type)) entities.SpaceArmors.Add(entity.armor_type);
                        if (entity.shield_type != "" && !entities.SpaceShields.Contains(entity.shield_type)) entities.SpaceShields.Add(entity.shield_type);
                        foreach (hardpoint hp in entity.consolidatedhps)
                        {
                            if (!(hp.damageType is null) && hp.damageType != "" && !entities.SpaceDamageTypes.Contains(hp.damageType)) entities.SpaceDamageTypes.Add(hp.damageType);
                        }
                    }
                    foreach (string cat in entity.categories)
                    {
                        if (cat != "" && !entities.SpaceCategories.Contains(cat)) entities.SpaceCategories.Add(cat);
                    }
                }
                else if (isFighter(entity))
                {
                    entities.fighters.Add(entity);

                    //random error checking section!
                    if(entity.bombingRunUnit != "") //todo check actual bomber trigger. Is_Bomber?
                    {
                        unit land = Entities_ObjectsFirstOrDefault(entity.bombingRunUnit, entities);
                        if (land.unitname is null) entities.readerrors += "\nCannot find land bombing run unit " + entity.bombingRunUnit + " for bomber type " + entity.unitname;
                        else
                        {
                            if(!(land.behaviors.Contains("LANDBOMBER_LOCOMOTOR") || land.modebehaviors.Contains("LANDBOMBER_LOCOMOTOR"))) entities.readerrors += "\nNo LANDBOMBER_LOCOMOTOR on " + land.unitname + " linked to  " + entity.unitname;
                            if (land.model == "") entities.readerrors += "\nNo model defined for unit " + land.unitname;
                            else
                            {
                                string datafile = getModFile("Art\\Models\\" + land.model, entities);
                                if(datafile == "") entities.readerrors += "\nCannot find model " + land.model + " for unit " + land.unitname;
                            }
                        }
                    }

                    if (parsearmor)
                    {
                        if (entity.armor_type != "" && !entities.SpaceArmors.Contains(entity.armor_type)) entities.SpaceArmors.Add(entity.armor_type);
                        if (entity.shield_type != "" && !entities.SpaceShields.Contains(entity.shield_type)) entities.SpaceShields.Add(entity.shield_type);
                        foreach (hardpoint hp in entity.consolidatedhps)
                        {
                            if (!(hp.damageType is null) && hp.damageType != "" && !entities.SpaceDamageTypes.Contains(hp.damageType)) entities.SpaceDamageTypes.Add(hp.damageType);
                        }
                    }
                    foreach (string cat in entity.categories)
                    {
                        if (cat != "" && !entities.SpaceCategories.Contains(cat)) entities.SpaceCategories.Add(cat);
                    }
                }
                else if (entity.companyunits.Count > 0)
                {
                    if (entity.hero) entities.heroCompanies.Add(entity);
                    else entities.groundCompanies.Add(entity);

                    if (parsearmor)
                    {
                        if (entity.armor_type != "" && !entities.GroundArmors.Contains(entity.armor_type)) entities.GroundArmors.Add(entity.armor_type);
                        if (entity.shield_type != "" && !entities.GroundShields.Contains(entity.shield_type)) entities.GroundShields.Add(entity.shield_type);
                        foreach (hardpoint hp in entity.consolidatedhps)
                        {
                            if (!(hp.damageType is null) && hp.damageType != "" && !entities.GroundDamageTypes.Contains(hp.damageType)) entities.GroundDamageTypes.Add(hp.damageType);
                        }
                    }
                    foreach (string cat in entity.categories)
                    {
                        if (cat != "" && !entities.GroundCategories.Contains(cat)) entities.GroundCategories.Add(cat);
                    }
                }
                else if (isContainer(entity))
                {
                    entities.containers.Add(entity);
                }
                else if (isGroundUnit(entity))
                {
                    if (entity.hero)
                    {
                        entities.groundHeroes.Add(entity);
                        getSpecUnitLists(entity, UnitSpecs, entities);
                    }
                    else entities.groundUnits.Add(entity);
                    if (parsearmor)
                    {
                        if (entity.armor_type != "" && !entities.GroundArmors.Contains(entity.armor_type)) entities.GroundArmors.Add(entity.armor_type);
                        if (entity.shield_type != "" && !entities.GroundShields.Contains(entity.shield_type)) entities.GroundShields.Add(entity.shield_type);
                        foreach (hardpoint hp in entity.consolidatedhps)
                        {
                            if (!(hp.damageType is null) && hp.damageType != "" && !entities.GroundDamageTypes.Contains(hp.damageType)) entities.GroundDamageTypes.Add(hp.damageType);
                        }
                    }
                    foreach (string cat in entity.categories)
                    {
                        if (cat != "" && !entities.GroundCategories.Contains(cat)) entities.GroundCategories.Add(cat);
                    }
                }
            }
        }

        entities.spaceUnits.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
        entities.groundCompanies.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
        entities.groundUnits.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
        entities.structures.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
        entities.spaceHeroes.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
        entities.heroCompanies.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
        entities.groundHeroes.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
        entities.containers.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
    }

    public static List<hardpoint> consolidateHardpoints(unit unidad, List<hardpoint> hps)
    {
        if (!(unidad.builtin.hpType is null))
        {
            if (unidad.builtin.range < 0)
            {
                unidad.builtin.range = unidad.range;
            }
            bool found = false;
            for (int j = 0; j < hps.Count; j++)
            {
                if (hpEquality(hps[j], unidad.builtin))
                {
                    hardpoint increment = hps[j];
                    increment.quantity++;
                    hps[j] = increment;
                    found = true;
                    break;
                }
            }
            if (!found) hps.Add(unidad.builtin); ;
        }
        foreach (string hardpoint in unidad.Hardpoints)
        {
            int index = LookupUntemplateID(hardpoint);
            for (int j = 0; j < entities.hardpointhashes[index].Count; j++)
            {
                hardpoint hp2 = entities.hardpoints[entities.hardpointhashes[index][j]];
                if (hp2.name == hardpoint)
                {
                    bool found = false;
                    for (int k = 0; k < hps.Count; k++)
                    {
                        if (hpEquality(hp2, hps[k]))
                        {
                            hardpoint increment = hps[k];
                            increment.quantity++;
                            hps[k] = increment;
                            found = true;
                            break;
                        }
                    }
                    if (!found) hps.Add(hp2);
                    break;
                }
            }
        }

        return hps;
    }

    public static List<hardpoint> consolidateSubcompanyHardpoints(unit subcompany, List<hardpoint> hps)
    {
        foreach (hardpoint hp in subcompany.consolidatedhps)
        {
            bool found = false;
            for (int k = 0; k < hps.Count; k++)
            {
                if (hpEquality(hp, hps[k]))
                {
                    hardpoint increment = hps[k];
                    increment.quantity += hp.quantity;
                    hps[k] = increment;
                    found = true;
                    break;
                }
            }
            if (!found) hps.Add(hp);
        }
        return hps;
    }

    public static List<String> readLuaSpawnLibrary(string[] UnitLib)
    {
        List<string> corenne = new List<string>();
        string spawn = "";
        foreach (string line in UnitLib)
        {
            if (line.Contains("[\""))
            {//Between [" and "] is the spawn name. May need to handle the version without that in the future
                spawn = line.Substring(line.IndexOf("[") + 2, line.IndexOf("]") - line.IndexOf("[") - 3);
            }
            if (line.Contains("Initial"))
            {
                string trimmed = fullTrim(line);
                int amount = trimmed.IndexOf("Initial=");
                string qty = trimmed.Substring(amount + 8, trimmed.IndexOf(",") - amount - 8);
                amount = Int32.Parse(qty);
                for (int i = 0; i < amount; i++) corenne.Add(spawn);
            }
        }
        return corenne;
    }

    public static string getGroundUnitLibraryPath(string unitname, entities entities)
    {
        List<string> paths = new List<string>();//Check several old ways of doing this for backwards compatibility
        paths.Add(getModFile("Scripts\\Library\\gameobjects\\ground-companies\\" + unitname + ".lua", entities));
        paths.Add(getModFile("Scripts\\Library\\eawx-mod-" + entities.modid + "\\gameobjects\\ground\\company-objects\\" + unitname + ".lua", entities));
        paths.Add(getModFile("Scripts\\Library\\eawx-mod-" + entities.modid + "\\gameobjects\\company-objects\\" + unitname + ".lua", entities));

        foreach (string path in paths)
        {
            if (path != "") return path;
        }
        return "";
    }

    public static List<string> getGroundUnitLibrary(string unitname, entities entities)
    {
        List<string> corenne = new List<string>();
        string path = getGroundUnitLibraryPath(unitname, entities);
        if (path != "") //fail return for getModFile
        {
            string[] UnitLib = File.ReadAllLines(path);
            corenne = readLuaSpawnLibrary(UnitLib);
        }
        return corenne;
    }

    public static string getSpaceUnitLibraryPath(string unitname, entities entities)
    {
        List<string> paths = new List<string>();//Check several old ways of doing this for backwards compatibility
        paths.Add(getModFile("Scripts\\Library\\gameobjects\\" + unitname + ".lua", entities));
        paths.Add(getModFile("Scripts\\Library\\eawx-mod-" + entities.modid + "\\gameobjects\\" + unitname + ".lua", entities));

        foreach (string path in paths)
        {
            if (path != "") return path;
        }
        return "";
    }

    public static List<string> getSpaceUnitLibrary(string unitname, entities entities)
    {
        List<string> corenne = new List<string>();
        string path = getSpaceUnitLibraryPath(unitname, entities);
        if (path != "") //fail return for getModFile
        {
            string[] UnitLib = File.ReadAllLines(path);
            corenne = readLuaSpawnLibrary(UnitLib);
        }
        return corenne;
    }

    public static int nextLuaLibSection(string line, int startindex)
    {
        int corenne = startindex;
        for (int c = startindex; c < line.Length; c++)
        {
            if (line[c] == ',' || line[c] == '}') return corenne;
                corenne++;
        }
        return corenne; //This is probably really bad if reached
    }

    public static string findStandardFighterFile(string standardtype, entities entities)
    {
        return getModFile("Scripts\\Library\\standard-fighters\\" + standardtype + ".lua", entities);
    }

    public static (string, float) evaluateStandardFighter(string type, string faction, string native, int tech, List<string> flags, List<string> research, entities entities)
    {
        string suffix = ""; //todo set mult according to suffix edits
        float mult = 1;
        if (type.Contains("_DOUBLE"))
        {
            type = type.Replace("_DOUBLE", "");
            suffix = "_DOUBLE";
        }
        else if (type.Contains("_HALF"))
        {
            type = type.Replace("_HALF", "");
            suffix = "_HALF";
        }
        else if (type.Contains("_TRIPLE"))
        {
            type = type.Replace("_TRIPLE", "");
            suffix = "_TRIPLE";
        }
        else if (type.Contains("_THIRD"))
        {
            type = type.Replace("_THIRD", "");
            suffix = "_THIRD";
        }

        //todo fake tag to set eval tech of fighters (XML too) so e.g. NCMP uses high tech
        faction factionobj = FactionFromCodeName(faction, entities);
        string alias = "";
        if (factionobj.codename is null) alias = faction;
        else if (factionobj.alias != "") alias = factionobj.alias.ToUpper();
        faction = faction.ToUpper();
        string corenne = type;
        string[] lines = File.ReadAllLines(getModFile("Scripts\\Library\\StandardFighterFunctions.lua", entities));
        bool found = false;
        List<string> amalgams = new List<string>();
        foreach (string line in lines)
        {
            if (found)
            {
                string[] split = line.Split('\"');
                for (int i = 1; i < split.Length; i += 2)
                {
                    amalgams.Add(split[i]);
                }
                break;
            }
            if (line.Contains("Is_Amalgam")) found = true;
        }
        //split on ", take evey even index
        lines = File.ReadAllLines(findStandardFighterFile(type, entities));
        bool intable = false; //reading simpletypes
        int iflevel = 0;
        List<bool> foundif = new List<bool> { false }; //Has the relevant section of the if block been found
        List<bool> checkif = new List<bool> { true }; //Should the code in the current if block be evaluated
        found = false; //skipping to the first return
        List<string> simpleindices = new List<string>();
        List<string> simpletypes = new List<string>();
        foreach (string lineraw in lines)
        {
            string line = removeLuaComment(lineraw);
            if (line.Contains("return"))
            {
                if (found) return (corenne, mult);
                else found = true;
            }
            else if (line.Contains("{"))
            {
                intable = true;
            }
            else if (intable && line.Contains("}"))
            {
                intable = false;
            }
            else if (intable)
            {
                string[] split = line.Split('=');
                if(split.Length > 1)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        string trimmed = split[i].Replace("\"", "").Replace("[", "").Replace("]", "").Replace(",", "").Trim();
                        if (i == 0) simpleindices.Add(trimmed);
                        if (i == 1) simpletypes.Add(trimmed);
                    }
                }
            }
            else if (line.Contains("if "))
            {
                if (!line.Contains("elseif"))
                {
                    bool leveleval = checkif[iflevel];
                    iflevel++;
                    if (checkif.Count <= iflevel)
                    {
                        checkif.Add(leveleval);
                        foundif.Add(!leveleval);
                    }
                    else
                    {
                        checkif[iflevel] = leveleval;
                        foundif[iflevel] = !leveleval;
                    }
                }
                else
                {
                    if (foundif[iflevel]) checkif[iflevel] = false;
                }
                if (!foundif[iflevel])
                {
                    if (line.Contains("simpletypes"))
                    {
                        string simple = "";
                        if (line.Contains("owner")) simple = faction;
                        else if (line.Contains("alias")) simple = alias;
                        for(int index = 0; index < simpleindices.Count; index++)
                        {
                            if (simple == simpleindices[index])
                            {
                                corenne = simpletypes[index];
                                foundif[iflevel] = true;
                                break;
                            }
                        }
                    }
                    else
                    {
                        int parenlevel = 0;
                        List<bool> value = new List<bool> { false };
                        List<bool> orcomplete = new List<bool> { false };
                        List<bool> andblock = new List<bool> { false };
                        string[] split = line.Replace("(\"", "|").Replace("Check_Flags(", "Check_Flags|").Replace("TestValid(", "TestValid|").Replace("GameRandom.Free_Random(", "Free_Random|").Replace("Double_Suffix(", "Double_Suffix|").Replace("Is_Amalgam(owner)", "Is_Amalgam").Replace("elseif", "(").Replace("if", "(").Replace(" and", "&:").Replace(" or", ":").Replace("then", ")").Split(':');
                        for(int i = 0; i < split.Length; i++)
                        {
                            string block = split[i];
                            bool andmode;
                            if (block.Contains("&"))
                            {
                                andmode = true;
                                block = block.Replace("&", "");
                            }
                            else andmode = false;
                            if (block.Contains("("))
                            {
                                for(int paren = 0; paren < block.Count(x => x == '('); paren++)
                                {
                                    parenlevel++;
                                    if(value.Count <= parenlevel)
                                    {
                                        value.Add(false);
                                        orcomplete.Add(false);
                                        andblock.Add(false);
                                    }
                                    else
                                    {
                                        value[parenlevel] = false;
                                        orcomplete[parenlevel] = false;
                                        andblock[parenlevel] = false;
                                    }
                                }
                                block = block.Replace("(", "");
                            }
                            block = block.Replace("(", "");
                            bool eval = false;
                            bool inverteval = false;
                            if (block.Contains("not"))
                            {
                                block = block.Replace("not", "");
                                inverteval = true;
                            }
                            block = block.Trim();
                            if (andblock[parenlevel] && andmode || orcomplete[parenlevel])
                            {//can skip evaluation if an and cannot be true because of an earlier false or if an or must be true because of an earlier true
                                if (block.Contains("TestValid") || block.Contains("Free_Random") || block.Contains("Double_Suffix"))
                                {//do still need to clear any function parentheses
                                    int close = block.IndexOf(")");
                                    if (close > 0) block = block.Substring(0, close - 1) + block.Substring(close + 1, block.Length - close - 1);
                                }
                                if (orcomplete[parenlevel]) eval = true;
                            }
                            else
                            {
                                if (block.Contains("Get_Fighter_Research"))
                                {
                                    eval = false;
                                    block = block.Replace("\")", "|");
                                    string[] checksplit = block.Split('|');
                                    if (checksplit.Length > 2)
                                    {
                                        string check = checksplit[1].Replace("\"", "");
                                        if (research.Contains(check)) eval = true;
                                    }
                                }
                                else if (block.Contains("is_main_empire"))
                                {
                                    if (research.Contains("is_main_empire")) eval = true;
                                    else eval = false;
                                }
                                else if (block.Contains("Is_Amalgam"))
                                {
                                    block = block.Replace("\")", "|");
                                    if (amalgams.Contains(faction)) alias = native;
                                    else eval = false;
                                }
                                else if (block.Contains("Check_Flags"))
                                {
                                    eval = false;
                                    block = block.Replace("\")", "|");
                                    string[] checksplit = block.Split('|');
                                    if(checksplit.Length > 2)
                                    {
                                        string check = checksplit[1].Replace("\"","");
                                        check = check.Substring(6, check.Length - 6);
                                        if (flags.Contains(check)) eval = true;
                                    }
                                }
                                else if (block.Contains("Find_First_Object"))
                                {
                                    eval = false;
                                    block = block.Replace("\")", "|");
                                }
                                else if (block.Contains("TestValid"))
                                {
                                    eval = false;
                                    block = block.Replace("\")", "|");
                                    int close = block.IndexOf(")");
                                    if (close > 0) block = block.Substring(0, close - 1) + block.Substring(close + 1, block.Length - close - 1);
                                }
                                else if (block.Contains("Free_Random"))
                                {
                                    eval = false;
                                    int close = block.IndexOf(")");
                                    if (close > 0) block = block.Substring(0, close - 1) + block.Substring(close + 1, block.Length - close - 1);
                                }
                                else if (block.Contains("Double_Suffix"))
                                {
                                    eval = false;
                                    int close = block.IndexOf(")");
                                    if (close > 0) block = block.Substring(0, close - 1) + block.Substring(close + 1, block.Length - close - 1);
                                }
                                else
                                {
                                    int mode = 0;
                                    if (block.Contains("<"))
                                    {
                                        block = block.Replace("<", "=");
                                        mode = 1;
                                    }
                                    else if (block.Contains("<="))
                                    {
                                        block = block.Replace("<=", "=");
                                        mode = 2;
                                    }
                                    else if (block.Contains("=="))
                                    {
                                        block = block.Replace("==", "=");
                                        mode = 3;
                                    }
                                    else if (block.Contains(">=")) //Must check before plain >
                                    {
                                        block = block.Replace(">=", "=");
                                        mode = 5;
                                    }
                                    else if (block.Contains(">"))
                                    {
                                        block = block.Replace(">", "=");
                                        mode = 4;
                                    }
                                    else if (block.Contains("~="))
                                    {
                                        block = block.Replace("~=", "=");
                                        mode = 6;
                                    }
                                    string[] sides = block.Split('=');
                                    if (sides.Length == 2)
                                    {
                                        string leftstring = "";
                                        string rightstring = "";
                                        int leftnum = -1;
                                        int rightnum = -1;
                                        for (int j = 0; j < 2; j++)
                                        {
                                            string str = sides[j].Replace(")","").Trim(); //remove for parsing here, but they need to stay on the main block
                                            int num = -1;
                                            if (str == "techLevel" || str == "regime")
                                            {
                                                num = tech;
                                                str = "";
                                            }
                                            else if (str == "owner")
                                            {
                                                str = faction;
                                            }
                                            else if (str == "alias")
                                            {
                                                str = alias;
                                            }
                                            else if (str == "native")
                                            {
                                                str = native;
                                            }
                                            else if (str == "paint")
                                            {
                                                str = "paint"; //todo turning this into a research would be ideal
                                            }
                                            else
                                            {
                                                if (str.Contains("\"")) str = str.Replace("\"", "");
                                                else
                                                {
                                                    try
                                                    {
                                                        num = int.Parse(str);
                                                        str = "";
                                                    }
                                                    catch
                                                    {
                                                        string st = "Unknown string type";
                                                    }
                                                }
                                            }

                                            if (j == 0)
                                            {
                                                leftstring = str;
                                                leftnum = num;
                                            }
                                            else
                                            {
                                                rightstring = str;
                                                rightnum = num;
                                            }
                                        }

                                        switch (mode)
                                        {
                                            case 1:
                                                eval = leftnum < rightnum;
                                                break;
                                            case 2:
                                                eval = leftnum <= rightnum;
                                                break;
                                            case 3:
                                                if (leftstring == "" && rightstring == "") eval = leftnum == rightnum;
                                                else eval = String.Equals(leftstring, rightstring, StringComparison.OrdinalIgnoreCase);
                                                break;
                                            case 4:
                                                eval = leftnum > rightnum;
                                                break;
                                            case 5:
                                                eval = leftnum >= rightnum;
                                                break;
                                            case 6:
                                                if (leftstring == "" && rightstring == "") eval = leftnum != rightnum;
                                                else eval = !String.Equals(leftstring, rightstring, StringComparison.OrdinalIgnoreCase);
                                                break;
                                        }
                                    }
                                }
                            }
                            if (inverteval) eval = !eval;
                            if (block.Contains(")"))
                            {
                                int decrement = block.Count(x => x == ')');
                                for (int paren = 0; paren < decrement; paren++)
                                {
                                    if(orcomplete[parenlevel]) value[parenlevel] = true;
                                    else if (andblock[parenlevel]) value[parenlevel] = false;
                                    else value[parenlevel] = eval;
                                    parenlevel--;

                                }
                                if(parenlevel == 0)
                                {
                                    checkif[iflevel] = value[1];
                                    if (value[1]) foundif[iflevel] = true; //if found, block any trailing else block
                                }
                            }
                            if (parenlevel > 0)
                            {
                                if (!(andblock[parenlevel] && andmode || orcomplete[parenlevel]))
                                {
                                    if (andmode)
                                    {
                                        if (!eval) andblock[parenlevel] = true;
                                    }
                                    else
                                    {
                                        andblock[parenlevel] = false;
                                        if (eval) orcomplete[parenlevel] = true;
                                    }
                                    value[parenlevel] = eval;
                                }
                            }
                        }
                    }
                }
            }
            else if (line.Trim() == "else")
            {
                if (!foundif[iflevel]) checkif[iflevel] = true;
                else checkif[iflevel] = false;
            }
            else if (line.Trim() == "end")
            {
                if(iflevel > 0) iflevel--;
            }
            else if (!line.Contains("Evaluate_Fighters") && !line.Contains("..")  && line.Contains("=") && checkif[iflevel] && !line.Contains("simpletypes") && !line.Contains("["))
            {
                string[] split = line.Split('=');
                string value = "";
                for (int i = 1; i >= 0; i--)
                {
                    string trimmed = split[i].Replace("\"", "").Replace("[", "").Replace("]", "").Replace(",", "").Replace("local", "").Trim();
                    if (i == 0)
                    {
                        switch (trimmed)
                        {
                            case "alias":
                                alias = value;
                                break;
                            case "owner":
                                faction = value;
                                break;
                            case "fighter":
                                corenne = value;
                                break;
                        }
                    }
                    if (i == 1) value = trimmed;
                }
            }
        }
        return (corenne, mult);
    }

    public static (List<garrison_lua>, string native, List<string>) readObjectLuaLibrary(string unitname, entities entities, bool log = false) //todo: change this to edit the unit so it can save other properties like native
    {
        
        string native = "";
        List<string> flags = new List<string>();
        List<garrison_lua> corenne = new List<garrison_lua>();
        try
        {
            string path = getSpaceUnitLibraryPath(unitname, entities);
            if (path != "") //fail return for getModFile
            {
                if (log) loadlog("\tFound Lua file " + path);
                string[] UnitLib = File.ReadAllLines(path);
                string spawn = "";
                int initial = 0;
                int reserve = 0;
                int indentlevel = 0;
                bool checkfighters = false;
                foreach (string line in UnitLib)
                {
                    indentlevel += line.Count(c => c == '{') - line.Count(c => c == '}');
                    if (indentlevel == 1 && line.Contains("Native"))
                    {
                        native = line.Substring(line.IndexOf("\"") + 1, line.LastIndexOf("\"") - line.IndexOf("\"") - 1);
                    }
                    if (indentlevel == 1 && line.Contains("FighterFlags"))
                    {
                        string flaglist = line.Substring(line.IndexOf("{") + 1, line.LastIndexOf("}") - line.IndexOf("{") - 1);
                        flaglist = flaglist.Replace("\"", "");
                        string[] split = flaglist.Split(',');
                        foreach (string flag in split) flags.Add(flag.Trim());
                    }
                    if (checkfighters)
                    {
                        if (line.Contains("[\""))
                        {//Between [" and "] is the spawn name. May need to handle the version without that in the future
                            spawn = line.Substring(line.IndexOf("[") + 2, line.IndexOf("]") - line.IndexOf("[") - 3);
                        } //todo the future has arrived
                        if (spawn == "" && line.Contains("="))
                        {
                            spawn = line.Substring(0, line.IndexOf("=") - 1).Trim();
                        }
                        if (line.Contains("Initial"))
                        {
                            List<string> rtrue = new List<string>();
                            List<string> rfalse = new List<string>();
                            List<string> htrue = new List<string>();
                            List<string> hfalse = new List<string>();

                            string trimmed = fullTrim(line);
                            string faction = line.Substring(0, line.IndexOf("=") - 1).Trim();

                            int amount = trimmed.IndexOf("Initial=");
                            string qty = trimmed.Substring(amount + 8, nextLuaLibSection(trimmed, amount) - amount - 8);
                            initial = Int32.Parse(qty);

                            if (line.Contains("Reserve"))
                            {
                                amount = trimmed.IndexOf("Reserve=");
                                qty = trimmed.Substring(amount + 8, nextLuaLibSection(trimmed, amount) - amount - 8);
                                reserve = Int32.Parse(qty);
                            }

                            bool[] tech = new bool[16]; //Probably enough for futureproofing. Maybe it fits into 2 bytes this way?
                            tech = Enumerable.Repeat(true, tech.Length).ToArray(); //Assume all true
                            if (line.Contains("TechLevel"))
                            {
                                tech = new bool[16]; //unless a techlevel is defined
                                try
                                {
                                    if (line.Contains("(99)")) continue; //Often used to disable a particular fighter spawn for a faction
                                    amount = trimmed.IndexOf("TechLevel=");
                                    string comp = trimmed.Substring(amount + 10, trimmed.IndexOf(")") - amount - 10);
                                    if (comp.Contains("GreaterOrEqualTo"))
                                    {
                                        qty = comp.Substring(17, comp.Length - 17); //Length of comparator name + opening paren
                                        amount = Int32.Parse(qty);
                                        for (int t = amount; t < tech.Length; t++) tech[t] = true;
                                    }
                                    else if (comp.Contains("GreaterThan"))
                                    {
                                        qty = comp.Substring(12, comp.Length - 12);
                                        amount = Int32.Parse(qty);
                                        for (int t = amount + 1; t < tech.Length; t++) tech[t] = true;
                                    }
                                    else if (comp.Contains("LessThan"))
                                    {
                                        qty = comp.Substring(9, comp.Length - 9);
                                        amount = Int32.Parse(qty);
                                        for (int t = 0; t < amount; t++) tech[t] = true;
                                    }
                                    else if (comp.Contains("LessOrEqualTo"))
                                    {
                                        qty = comp.Substring(14, comp.Length - 14);
                                        amount = Int32.Parse(qty);
                                        for (int t = 0; t <= amount; t++) tech[t] = true;
                                    }
                                    else if (comp.Contains("EqualTo")) //Else is mostly a microoptimization, but it also blocks EqualTo from matching to GreaterOrEqualTo/LessOrEqualTo and triggering an exception/skip
                                    {
                                        qty = comp.Substring(8, comp.Length - 8);
                                        amount = Int32.Parse(qty);
                                        tech[amount] = true;
                                    }
                                    else if (comp.Contains("InInterval"))
                                    {
                                        qty = comp.Substring(11, comp.Length - 11);
                                        string[] split = qty.Split(',');
                                        amount = Int32.Parse(split[0]);
                                        int end = Int32.Parse(split[1]);
                                        for (int t = amount; t <= end; t++) tech[t] = true;
                                    }
                                    else if (comp.Contains("IsOneOf"))
                                    {
                                        qty = comp.Substring(9, comp.Length - 10); //Trim one extra off each side for the { }
                                        string[] split = qty.Split(',');
                                        foreach (string oneof in split)
                                        {
                                            amount = Int32.Parse(oneof);
                                            tech[amount] = true;
                                        }
                                    }
                                }
                                catch { continue; } //Generalize the 99 clause
                            }
                            if (line.Contains("ResearchType"))
                            {
                                amount = trimmed.IndexOf("ResearchType=");
                                qty = trimmed.Substring(amount + 13, nextLuaLibSection(trimmed, amount) - amount - 13).Replace("\"", "");
                                if (qty.Contains("{"))
                                {
                                    string[] split = qty.Substring(1, qty.Length - 2).Split(',');
                                    foreach (string rtype in split)
                                    {
                                        if (rtype.Contains("~")) rfalse.Add(rtype.Replace("~", ""));
                                        else rtrue.Add(rtype);
                                    }
                                }
                                else
                                {
                                    if (qty.Contains("~")) rfalse.Add(qty.Replace("~", ""));
                                    else rtrue.Add(qty);
                                }
                            }
                            //todo hero overrides
                            string cut = spawn;
                            bool standard = false;
                            bool random = false;

                            float squad_size = 1;
                            if (spawn.Contains("_DOUBLE"))
                            {
                                squad_size = 2;
                                cut = spawn.Replace("_DOUBLE", "");
                            }
                            else if (spawn.Contains("_HALF"))
                            {
                                squad_size = 0.5f;
                                cut = spawn.Replace("_HALF", "");
                            }
                            else if (spawn.Contains("_THIRD"))
                            {
                                squad_size = 1f / 3;
                                cut = spawn.Replace("_THIRD", "");
                            }
                            else if (spawn.Contains("_TRIPLE"))
                            {
                                squad_size = 3;
                                cut = spawn.Replace("_TRIPLE", "");
                            }

                            string name = spawn.Replace("_", " ");
                            fightermode fightermode = fightermode.fighter; //Technically standard/random types should check if this is 0, but that currently only applies to Eyttyrmin Batiiv and probably has to wait if/until types are evaluated anyway
                            float cp = 0;
                            if (getModFile("Scripts\\Library\\standard-fighters\\" + cut + ".lua", entities) != "") standard = true;
                            else if (getModFile("Scripts\\Library\\random-fighters\\" + cut + ".lua", entities) != "") random = true;
                            else
                            {
                                int index = LookupUntemplateID(spawn);
                                if (index < entities.objecthashes.Count)
                                {
                                    foreach (int cachedindex in entities.objecthashes[index])
                                    {
                                        unit spawntype = entities.objects[cachedindex];
                                        if (spawntype.unitname.ToUpper() == spawn)
                                        {
                                            name = spawntype.username;
                                            cp = spawntype.cp;
                                        }
                                    }
                                }
                            }
                            if (cp == 0)
                            {
                                if (spawn.Contains("BOMBER")) fightermode = fightermode.bomber;
                            }

                            garrison_lua entry = new garrison_lua
                            {
                                unitname = spawn,
                                username = name,
                                ownerAlias = faction,
                                upfront = initial,
                                reserve = reserve,
                                squad_size = squad_size,
                                cp = cp,
                                fightermode = fightermode,
                                standard = standard,
                                random = random,
                                tech = tech,
                                ResearchRequired = rtrue,
                                ResearchForbidden = rfalse,
                                HeroesToEnable = htrue,
                                HeroesToDisable = hfalse,
                            };
                            corenne.Add(entry);
                        }

                        if (line.Contains("}") && indentlevel == 2)
                        {
                            //todo handle standard fighters, get size from name in general and in the case of them in specific

                            spawn = "";
                        }

                        if (indentlevel == 0) break;
                    }
                    else
                    {
                        if (line.Contains("Spawn_Units") || line.Contains("Fighters")) checkfighters = true;
                        if (line.Contains("FULLINHERIT") || line.Contains("FIGHTERINHERIT"))
                        {
                            int index = line.IndexOf("\"") + 1;
                            string inherit = line.Substring(index, nextLuaLibSection(line, index) - index - 1);
                            if (log) loadlog("\tFound inheritance " + inherit);
                            return readObjectLuaLibrary(inherit, entities, log);
                        }
                    }
                }
            }
            if (log) loadlog("\tFinished reading Lua file");
        }
        catch (Exception e)
        {
            if (log) loadlog("\tException reading Lua file: " + e.Message);
        }

        return (corenne, native, flags);
    }

    public static void loadlog(string line)
    {
        File.AppendAllText("Readlog.txt", line + Environment.NewLine);
    }

    public static void resetlog()
    {
        File.WriteAllText("Readlog.txt","");
    }

    public static void unitToCompanyData(entities entities, bool log = false)
    {//todo hash units, companies, and containers. But even in TR this is ~2 seconds and a minor gain
        string limpath = getModFile("Scripts\\Library\\BuildLimitLibrary.lua", entities);
        string[] luabuild = new string[0];
        if (limpath != "") luabuild = File.ReadAllLines(limpath);
        for (int i = 0; i < entities.objects.Count; i++)
        {
            unit company = entities.objects[i];
            if (company.percompany > 0 || company.unitname.Contains("_Group")) //Only companies, squadrons, and suchlike need to be considered
            {
                if(log) loadlog("Checking company data for " + company.unitname);
                string caps = "\"" + company.unitname.ToUpper() + "\"";
                //Check for Lua build limits
                for (int j = 0; j < luabuild.Length; j++)
                {
                    if (luabuild[j].Contains(caps))
                    {
                        if (log) loadlog("\tFound Lua build limit");
                        bool unclosed = true;
                        int k = j;
                        while (unclosed && k < luabuild.Length) //Shouldn't need the fallback if there are no syntax errors, but...
                        {
                            if (luabuild[k].Contains("}")) unclosed = false;
                            if (luabuild[k].Contains("current_limit"))
                            {
                                string trimmed = fullTrim(luabuild[k]);
                                int start = trimmed.LastIndexOf("=") + 1;
                                int end = trimmed.LastIndexOf(",");
                                if (trimmed.Contains("}")) end = trimmed.LastIndexOf("}");
                                if (end < 0) end = trimmed.Length;
                                string value = trimmed.Substring(start, end - start);
                                company.limit_concurrent = Int32.Parse(value);
                            }
                            if (luabuild[k].Contains("lifetime_limit"))
                            {
                                string trimmed = fullTrim(luabuild[k]);
                                int start = trimmed.LastIndexOf("=") + 1;
                                int end = trimmed.LastIndexOf(",");
                                if (trimmed.Contains("}")) end = trimmed.LastIndexOf("}"); //Not used when written in 2026-05-02, but let's be thorough! For that matter the next two lines never mattered as of now
                                if (end < 0) end = trimmed.Length;
                                string value = trimmed.Substring(start, end - start);
                                company.limit_lifetime = Int32.Parse(value);
                            }
                            k++;
                        }
                    }
                }

                //Init company data
                if (company.consolidatedhps.Count == 0) company.consolidatedhps = new List<hardpoint>();
                if (company.subcompanies is null || company.subcompanies.Count == 0) company.subcompanies = new List<quantizedObject>();
                if (company.consolidatedUnits is null || company.consolidatedUnits.Count == 0) company.consolidatedUnits = new List<quantizedObject>();
                //If spawner setup, get the list of spawned objects from the spawner's lua file and replace the original list with it
                List<string> newcompanyunits = new List<string>();
                company.spawner_dummies = new List<string>();
                foreach (string target in company.companyunits)
                {
                    if (target.Contains("_Dummy"))
                    {
                        if (log) loadlog("\tChecking EaWX infantry spawner");
                        List<string> returned = getGroundUnitLibrary(target, entities);
                        foreach (string unit in returned) newcompanyunits.Add(unit);
                        company.spawner_dummies.Add(target);
                    }
                    //else newcompanyunits.Add(target); //Will need this if spawners are ever mixed with regular units
                }
                if (company.unitname.Contains("_Group"))
                {
                    if (log) loadlog("\tChecking EaWX gunship group spawner");
                    List<string> returned = getSpaceUnitLibrary(company.unitname, entities);
                    foreach (string unit in returned) newcompanyunits.Add(unit);
                    if (newcompanyunits.Count > 0)
                    {
                        company.consolidatedhps = new List<hardpoint>(); //Groups generally variant off of the base unit and have HPs that don't count
                        company.spawner_dummies.Add(company.unitname);
                    }
                    else continue;
                }
                if (newcompanyunits.Count > 0) company.companyunits = newcompanyunits;

                //Convert identical units in company (you know, most of them) into a multiplier instead of another pass through the loop
                foreach (string unidad in company.companyunits)
                {
                    if (log) loadlog("\tAdding unit " + unidad + " to company");
                    quantizedObject q = new quantizedObject
                    {
                        quantity = 1,
                        codename = unidad,
                        username = "", //We don't know it yet, get it the same time as stats
                    };
                    company.consolidatedUnits = quantizedAdd(company.consolidatedUnits, q);
                }
                company.hp = 0;
                company.shield = 0;
                company.regen = 0;
                company.garrison_slots = 0;
                company.garrison_value = 0;
                company.cp = 0;
                bool use_unit_garrison = true;
                if (company.container != "")
                {
                    if (log) loadlog("\tChecking for container");
                    int index = LookupUntemplateID(company.container);
                    if (index < entities.objecthashes.Count)
                    {
                        for (int j = 0; j < entities.objecthashes[index].Count; j++)
                        {
                            unit contain = entities.objects[entities.objecthashes[index][j]];
                            if (contain.unitname == company.container)
                            {
                                if (log) loadlog("Found container " + contain.unitname);
                                use_unit_garrison = false;
                                company.garrison_value = contain.garrison_value;
                                company.garrison_type = contain.garrison_type; //The container probably should win even if the company has one defined
                                break;
                            }
                        }
                    }
                }
                for (int j = 0; j < company.consolidatedUnits.Count; j++)
                {
                    quantizedObject q = company.consolidatedUnits[j];
                    if (log) loadlog("\tChecking for data for unit type " + q.codename);
                    int index = LookupUntemplateID(q.codename);
                    if (index < entities.objecthashes.Count)
                    {
                        for (int k = 0; k < entities.objecthashes[index].Count; k++)
                        {
                            unit unit = entities.objects[entities.objecthashes[index][k]];
                            if (unit.unitname.ToUpper() == q.codename.ToUpper())
                            {
                                if (unit.percompany <= 0)
                                {
                                    if (log) loadlog("\tFound for data for unit type " + q.codename);
                                    q.codename = unit.unitname; //Check upper for Lua spawns that use units that are probably capitalized
                                    q.username = unit.username;
                                    company.consolidatedUnits[j] = q;
                                    if (company.BTS == "") company.BTS = unit.BTS;
                                    foreach (string terrain in unit.terrainMaps)
                                    {
                                        if (!company.terrainMaps.Contains(terrain)) company.terrainMaps.Add(terrain);
                                    }
                                    company.hp += unit.hp * q.quantity;
                                    company.shield += unit.shield * q.quantity;
                                    if (company.armor_type == "") company.armor_type = unit.armor_type; //There can't be many situations where armor types are mixed within a company
                                    if (company.shield_type == "") company.shield_type = unit.shield_type; //And even if there are, that is going to confuse everything about any calcs using it
                                    company.regen += unit.regen * q.quantity;
                                    company.garrison_slots += unit.garrison_slots * q.quantity;
                                    company.cp += unit.cp * q.quantity;
                                    if (use_unit_garrison) company.garrison_value += unit.garrison_value * q.quantity;
                                    if (company.locomotor_type == "") company.locomotor_type = unit.locomotor_type;
                                    if (company.speed < 0) company.speed = unit.speed;
                                    if (company.accel < 0) company.accel = unit.accel;
                                    if (company.turn < 0) company.turn = unit.turn;
                                    if (company.garrison_type == "") company.garrison_type = unit.garrison_type;
                                    if (company.categories.Count == 0) company.categories = unit.categories;
                                    if (company.flags.Count == 0) company.flags = unit.flags;
                                    if (company.fightermode == fightermode.not) company.fightermode = unit.fightermode;
                                    if (company.bombingRunUnit == "") company.bombingRunUnit = unit.bombingRunUnit;
                                    if (company.abilities.Count == 0) company.abilities = unit.abilities;
                                    if (company.unitabilities.Count == 0) company.unitabilities = unit.unitabilities;
                                    foreach (string behavior in unit.behaviors)
                                    {
                                        if (!company.behaviors.Contains(behavior)) company.behaviors.Add(behavior);
                                    }
                                    foreach (string behavior in unit.modebehaviors)
                                    {
                                        if (!company.modebehaviors.Contains(behavior)) company.modebehaviors.Add(behavior);
                                    }
                                    for (int l = 0; l < q.quantity; l++) company.consolidatedhps = consolidateHardpoints(unit, company.consolidatedhps);
                                    //company.categories = unit.categories;
                                }
                                else
                                {
                                    if (log) loadlog("\tFound for data for subcompany type " + q.codename);
                                    quantizedObject q2 = new quantizedObject
                                    {
                                        quantity = q.quantity,
                                        codename = unit.unitname,
                                        username = unit.username
                                    };
                                    company.subcompanies = quantizedAdd(company.subcompanies, q2);
                                }
                                break;
                            }
                        }
                    }
                }
                entities.objects[i] = company;
            }
        }
        //A second pass to apply unit data from subcompanies to the main company after all subs are collected
        //And it also does garrisons on the assumption that objects with subcompanies are not spawned, otherwise it'd have to be on a third pass
        for (int i = 0; i < entities.objects.Count; i++)
        {
            unit company = entities.objects[i];
            if (!(company.subcompanies is null) && company.subcompanies.Count > 0)
            {
                if (log) loadlog("Parsing subcompanies for  " + company.unitname);
                company.consolidatedUnits.Clear();
                company.hp = 0;
                company.shield = 0;
                company.percompany = 0;
                company.regen = 0;
                company.garrison_slots = 0;
                company.garrison_value = 0;
                foreach (quantizedObject subcomp in company.subcompanies)
                {
                    if (log) loadlog("\tChecking for data for subcompany type " + subcomp.codename);
                    int index = LookupUntemplateID(subcomp.codename);
                    if (index < entities.objecthashes.Count)
                    {
                        for (int j = 0; j < entities.objecthashes[index].Count; j++)
                        {
                            unit subcompany = entities.objects[entities.objecthashes[index][j]];
                            if (subcompany.unitname == subcomp.codename)
                            {
                                if (log) loadlog("\tFound for data for subcompany type " + subcomp.codename);
                                company.percompany += subcompany.percompany * subcomp.quantity;
                                if (company.BTS == "") company.BTS = subcompany.BTS;
                                foreach (string terrain in subcompany.terrainMaps)
                                {
                                    if (!company.terrainMaps.Contains(terrain)) company.terrainMaps.Add(terrain);
                                }
                                company.hp += subcompany.hp * subcomp.quantity;
                                company.shield += subcompany.shield * subcomp.quantity;
                                if (company.armor_type == "") company.armor_type = subcompany.armor_type; //There can't be many situations where armor types are mixed within a company
                                if (company.shield_type == "") company.shield_type = subcompany.shield_type; //And even if there are, that is going to confuse everything about any calcs using it
                                company.regen += subcompany.regen * subcomp.quantity;
                                company.garrison_slots += subcompany.garrison_slots * subcomp.quantity;
                                company.garrison_value += subcompany.garrison_value * subcomp.quantity;
                                company.cp += subcompany.cp * subcomp.quantity;
                                if (company.locomotor_type == "") company.locomotor_type = subcompany.locomotor_type;
                                if (company.speed < 0) company.speed = subcompany.speed;
                                if (company.accel < 0) company.accel = subcompany.accel;
                                if (company.turn < 0) company.turn = subcompany.turn;
                                if (company.garrison_type == "") company.garrison_type = subcompany.garrison_type;
                                if (company.categories.Count == 0) company.categories = subcompany.categories;
                                if (company.flags.Count == 0) company.flags = subcompany.flags;
                                if (company.fightermode == fightermode.not) company.fightermode = subcompany.fightermode;
                                if (company.bombingRunUnit == "") company.bombingRunUnit = subcompany.bombingRunUnit;
                                if (company.abilities.Count == 0) company.abilities = subcompany.abilities;
                                if (company.unitabilities.Count == 0) company.unitabilities = subcompany.unitabilities;
                                foreach (string behavior in subcompany.behaviors)
                                {
                                    if (!company.behaviors.Contains(behavior)) company.behaviors.Add(behavior);
                                }
                                foreach (string behavior in subcompany.modebehaviors)
                                {
                                    if (!company.modebehaviors.Contains(behavior)) company.modebehaviors.Add(behavior);
                                }
                                for (int k = 0; k < subcomp.quantity; k++)
                                {
                                    company.consolidatedhps = consolidateSubcompanyHardpoints(subcompany, company.consolidatedhps);
                                    foreach (quantizedObject unit in subcompany.consolidatedUnits) company.consolidatedUnits = quantizedAdd(company.consolidatedUnits, unit);
                                }
                                //company.categories = unit.categories;
                                //else company.subcompanies.Add(unit.unitname); I don't believe there are any or ever will be any reason for triply nested companies
                                break;
                            }
                        }
                    }
                }
                entities.objects[i] = company;
                if (log) loadlog("Unit complete");
            }
            if (company.garrison.Count > 0)
            {
                if (log) loadlog("Parsing garrisons for  " + company.unitname);
                List<string> finalBombers = new List<string>();
                List<string> bomberTypes = new List<string>();
                List<string> landTypes = new List<string>();
                string lastbomber = "";
                int highest_tech = 0; //The structure of parsing should mean the inital set is in ascending tech order
                List<garrison_entry> new_garrison = new List<garrison_entry>();
                foreach (garrison_entry initial_entry in company.garrison)
                {
                    int newtech = initial_entry.parsingtech;
                    bool found = false;
                    for (int j = 0; j < new_garrison.Count; j++)
                    {
                        garrison_entry new_gar = new_garrison[j];
                        if (newtech > highest_tech)
                        {
                            //If there is a gap in tech, copy last defined tech to all values in it
                            for (int techid = highest_tech + 1; techid < newtech; techid++)
                            {
                                new_gar.tech[techid] = new_gar.tech[highest_tech];
                                new_gar.upfront[techid] = new_gar.upfront[highest_tech];
                                new_gar.reserve[techid] = new_gar.reserve[highest_tech];
                            }
                        }
                        if (initial_entry.unitname == new_gar.unitname)
                        {
                            found = true;
                            new_gar.tech[newtech] = true;
                            new_gar.upfront[newtech] = initial_entry.parsingupfront;
                            new_gar.reserve[newtech] = initial_entry.parsingreserve;
                            new_garrison[j] = new_gar;
                            if (new_gar.fightermode == fightermode.bomber) lastbomber = landTypes[bomberTypes.FindIndex(s => s == new_gar.unitname)];
                            //do not break or any skipped units will not have tech updated
                        }
                    }
                    if (!found)
                    {
                        int index = LookupUntemplateID(initial_entry.unitname);
                        if (log) loadlog("\tLooking for garrison type " + initial_entry.unitname);
                        float squad_size = 1;
                        string lower = initial_entry.unitname.ToLower();
                        if (lower.Contains("_double")) squad_size = 2;
                        else if (lower.Contains("_half")) squad_size = 0.5f;
                        else if (lower.Contains("_third")) squad_size = 1f / 3;
                        else if (lower.Contains("_triple")) squad_size = 3;
                        if (squad_size != 1) lower = initial_entry.unitname.Substring(0, initial_entry.unitname.LastIndexOf("_"));
                        else lower = initial_entry.unitname;

                        unit spawned = new unit();
                        if (index < entities.objecthashes.Count)
                        {
                            for (int j = 0; j < entities.objecthashes[index].Count; j++)
                            {
                                unit candidate = entities.objects[entities.objecthashes[index][j]];
                                if (String.Equals(candidate.unitname, lower, StringComparison.OrdinalIgnoreCase)) //Can't trust people to match case!
                                {
                                    if (log) loadlog("\tFound garrison type " + initial_entry.unitname);
                                    spawned = candidate;
                                    break;
                                }
                            }
                        }
                        garrison_entry new_garr = new garrison_entry
                        {
                            unitname = lower,
                            tech = new bool[6],
                            upfront = new int[6],
                            reserve = new int[6],
                            squad_size = squad_size,
                            username = spawned.username,
                            fightermode = spawned.fightermode,
                            cp = spawned.cp,
                        };
                        new_garr.tech[newtech] = true;
                        new_garr.upfront[newtech] = initial_entry.parsingupfront;
                        new_garr.reserve[newtech] = initial_entry.parsingreserve;
                        new_garrison.Add(new_garr);
                        if (new_garr.fightermode == fightermode.bomber)
                        {
                            lastbomber = spawned.bombingRunUnit;
                            bomberTypes.Add(initial_entry.unitname);
                            landTypes.Add(spawned.bombingRunUnit);
                        }
                    }
                    if (newtech > highest_tech)
                    {//Save the last bomber defined in each tech level, but don't list them multiple times
                        if (lastbomber != "" && !finalBombers.Contains(lastbomber)) finalBombers.Add(lastbomber);
                        lastbomber = "";
                        highest_tech = newtech;
                    }
                }
                for (int j = 0; j < new_garrison.Count; j++) //Copy last defined tech to any undefined up to the max
                {
                    garrison_entry new_gar = new_garrison[j];
                    for (int techid = highest_tech + 1; techid < 6; techid++)
                    {
                        new_gar.tech[techid] = new_gar.tech[highest_tech];
                        new_gar.upfront[techid] = new_gar.upfront[highest_tech];
                        new_gar.reserve[techid] = new_gar.reserve[highest_tech];
                    }
                    new_garrison[j] = new_gar;
                }
                if (lastbomber != "" && !finalBombers.Contains(lastbomber)) finalBombers.Add(lastbomber); //Save the last bomber loaded into memory if it isn't already saved from an earlier tech level
                company.bombingRunUnit = SerializeStringArray(finalBombers);
                company.garrison = new_garrison;

                entities.objects[i] = company;
                if (log) loadlog("Unit complete");
            }

            if (log) loadlog("Reading Lua garrison for " + company.unitname);
            (company.garrison_lua, company.garrison_native, company.garrison_flags) = readObjectLuaLibrary(company.unitname, entities);
            if (log) loadlog("Unit complete");

            if (company.garrison_lua.Count > 0)
            {
                entities.objects[i] = company;
            }
        }
    }

    public static List<unit> unitToCompanyDataForSorted(List<unit> companies, List<unit> units, List<unit> containers, entities entities, bool skip_step2 = false)
    {//todo hash units, companies, and containers. But even in TR this is ~2 seconds and a minor gain
        string limpath = getModFile("Scripts\\Library\\BuildLimitLibrary.lua", entities);
        string[] luabuild = new string[0];
        if (limpath != "") luabuild = File.ReadAllLines(limpath);
        for (int i = 0; i < companies.Count; i++)
        {
            unit company = companies[i];
            if (company.percompany > 0)
            {
                string caps = "\"" + company.unitname.ToUpper() + "\"";
                for (int j = 0; j < luabuild.Length; j++)
                {
                    if (luabuild[j].Contains(caps))
                    {
                        bool unclosed = true;
                        int k = j;
                        while (unclosed && k < luabuild.Length) //Shouldn't need the fallback if there are no syntax errors, but...
                        {
                            if (luabuild[k].Contains("}")) unclosed = false;
                            if (luabuild[k].Contains("current_limit"))
                            {
                                string trimmed = fullTrim(luabuild[k]);
                                int start = trimmed.LastIndexOf("=") + 1;
                                int end = trimmed.LastIndexOf(",");
                                if (trimmed.Contains("}")) end = trimmed.LastIndexOf("}");
                                if (end < 0) end = trimmed.Length;
                                string value = trimmed.Substring(start, end - start);
                                company.limit_concurrent = Int32.Parse(value);
                            }
                            if (luabuild[k].Contains("lifetime_limit"))
                            {
                                string trimmed = fullTrim(luabuild[k]);
                                int start = trimmed.LastIndexOf("=") + 1;
                                int end = trimmed.LastIndexOf(",");
                                if (trimmed.Contains("}")) end = trimmed.LastIndexOf("}"); //Not used when written in 2026-05-02, but let's be thorough! For that matter the next two lines never mattered as of now
                                if (end < 0) end = trimmed.Length;
                                string value = trimmed.Substring(start, end - start);
                                company.limit_lifetime = Int32.Parse(value);
                            }
                            k++;
                        }
                    }
                }

                if (company.consolidatedhps.Count == 0) company.consolidatedhps = new List<hardpoint>();
                if (company.subcompanies is null || company.subcompanies.Count == 0) company.subcompanies = new List<quantizedObject>();
                if (company.consolidatedUnits is null || company.consolidatedUnits.Count == 0) company.consolidatedUnits = new List<quantizedObject>();
                //If spawner setup, get the list of spawned objects from the spawner's lua file and replace the original list with it
                List<string> newcompanyunits = new List<string>();
                company.spawner_dummies = new List<string>();
                foreach (string target in company.companyunits)
                {
                    if (target.Contains("_Dummy"))
                    {
                        List<string> returned = getGroundUnitLibrary(target, entities);
                        foreach (string unit in returned) newcompanyunits.Add(unit);
                    }
                    //else newcompanyunits.Add(target); //Will need this if spawners are ever mixed with regular units
                    company.spawner_dummies.Add(target);
                }
                if (newcompanyunits.Count > 0) company.companyunits = newcompanyunits;

                //Convert identical units in company (you know, most of them) into a multiplier instead of another pass through the loop
                foreach(string unidad in company.companyunits)
                {
                    quantizedObject q = new quantizedObject
                    {
                        quantity = 1,
                        codename = unidad,
                        username = "", //We don't know it yet, get it the same time as stats
                    };
                    company.consolidatedUnits = quantizedAdd(company.consolidatedUnits, q);
                }
                company.hp = 0;
                company.shield = 0;
                company.regen = 0;
                company.garrison_slots = 0;
                company.garrison_value = 0;
                bool use_unit_garrison = true;
                if (company.container != "")
                {
                    foreach(unit contain in containers)
                    {
                        if(contain.unitname == company.container)
                        {
                            use_unit_garrison = false;
                            company.garrison_value = contain.garrison_value;
                            company.garrison_type = contain.garrison_type; //The container probably should win even if the company has one defined
                            break;
                        }
                    }
                }
                for (int j = 0; j < company.consolidatedUnits.Count; j++)
                {
                    quantizedObject q = company.consolidatedUnits[j];
                    foreach (unit unit in units)
                    {
                        if (unit.unitname.ToUpper() == q.codename.ToUpper())
                        {
                            if (unit.percompany <= 0)
                            {
                                q.codename = unit.unitname; //Check upper for Lua spawns that use units that are probably capitalized
                                q.username = unit.username;
                                company.consolidatedUnits[j] = q;
                                if (company.BTS == "") company.BTS = unit.BTS;
                                foreach(string terrain in unit.terrainMaps)
                                {
                                    if (!company.terrainMaps.Contains(terrain)) company.terrainMaps.Add(terrain);
                                }
                                company.hp += unit.hp * q.quantity;
                                company.shield += unit.shield * q.quantity;
                                if (company.armor_type == "") company.armor_type = unit.armor_type; //There can't be many situations where armor types are mixed within a company
                                if (company.shield_type == "") company.shield_type = unit.shield_type; //And even if there are, that is going to confuse everything about any calcs using it
                                company.regen += unit.regen * q.quantity;
                                company.garrison_slots += unit.garrison_slots * q.quantity;
                                if(use_unit_garrison) company.garrison_value += unit.garrison_value * q.quantity;
                                if (company.locomotor_type == "") company.locomotor_type = unit.locomotor_type;
                                if (company.speed < 0) company.speed = unit.speed;
                                if (company.accel < 0) company.accel = unit.accel;
                                if (company.turn < 0) company.turn = unit.turn;
                                if (company.garrison_type == "") company.garrison_type = unit.garrison_type;
                                if (company.categories.Count == 0) company.categories = unit.categories;
                                if (company.flags.Count == 0) company.flags = unit.flags;
                                foreach(string behavior in unit.behaviors)
                                {
                                    if (!company.behaviors.Contains(behavior)) company.behaviors.Add(behavior);
                                }
                                foreach (string behavior in unit.modebehaviors)
                                {
                                    if (!company.modebehaviors.Contains(behavior)) company.modebehaviors.Add(behavior);
                                }
                                for (int k = 0; k < q.quantity; k++) company.consolidatedhps = consolidateHardpoints(unit, company.consolidatedhps);
                                //company.categories = unit.categories;
                            }
                            break;
                        }
                    }
                    if (!skip_step2 && companies != units)
                    {
                        foreach (unit unit in companies)
                        {
                            if (unit.unitname.ToUpper() == q.codename.ToUpper()) //Lua values return in all caps
                            {
                                quantizedObject q2 = new quantizedObject
                                {
                                    quantity = q.quantity,
                                    codename = unit.unitname,
                                    username = unit.username
                                };
                                company.subcompanies = quantizedAdd(company.subcompanies, q2);
                                break;
                            }
                        }
                    }
                }
            }
            companies[i] = company;
        }
        if (!skip_step2 && companies != units)
        {
            for (int i = 0; i < companies.Count; i++)
            {
                unit company = companies[i];
                List<hardpoint> hps = new List<hardpoint>();
                if (company.subcompanies.Count > 0)
                {
                    company.consolidatedUnits.Clear();
                    company.hp = 0;
                    company.shield = 0;
                    company.percompany = 0;
                    company.regen = 0;
                    company.garrison_slots = 0;
                    company.garrison_value = 0;
                    foreach (quantizedObject subcomp in company.subcompanies)
                    {
                        foreach (unit subcompany in companies)
                        {
                            if (subcompany.unitname == subcomp.codename)
                            {
                                company.percompany += subcompany.percompany * subcomp.quantity;
                                if (company.BTS == "") company.BTS = subcompany.BTS;
                                foreach (string terrain in subcompany.terrainMaps)
                                {
                                    if (!company.terrainMaps.Contains(terrain)) company.terrainMaps.Add(terrain);
                                }
                                company.hp += subcompany.hp * subcomp.quantity;
                                company.shield += subcompany.shield * subcomp.quantity;
                                if (company.armor_type == "") company.armor_type = subcompany.armor_type; //There can't be many situations where armor types are mixed within a company
                                if (company.shield_type == "") company.shield_type = subcompany.shield_type; //And even if there are, that is going to confuse everything about any calcs using it
                                company.regen += subcompany.regen * subcomp.quantity;
                                company.garrison_slots += subcompany.garrison_slots * subcomp.quantity;
                                company.garrison_value += subcompany.garrison_value * subcomp.quantity;
                                if (company.locomotor_type == "") company.locomotor_type = subcompany.locomotor_type;
                                if (company.speed < 0) company.speed = subcompany.speed;
                                if (company.accel < 0) company.accel = subcompany.accel;
                                if (company.turn < 0) company.turn = subcompany.turn;
                                if (company.garrison_type == "") company.garrison_type = subcompany.garrison_type;
                                if (company.categories.Count == 0) company.categories = subcompany.categories;
                                if (company.flags.Count == 0) company.flags = subcompany.flags;
                                foreach (string behavior in subcompany.behaviors)
                                {
                                    if (!company.behaviors.Contains(behavior)) company.behaviors.Add(behavior);
                                }
                                foreach (string behavior in subcompany.modebehaviors)
                                {
                                    if (!company.modebehaviors.Contains(behavior)) company.modebehaviors.Add(behavior);
                                }
                                for (int j = 0; j < subcomp.quantity; j++)
                                {
                                    company.consolidatedhps = consolidateSubcompanyHardpoints(subcompany, company.consolidatedhps);
                                    foreach (quantizedObject unit in subcompany.consolidatedUnits) company.consolidatedUnits = quantizedAdd(company.consolidatedUnits, unit);
                                }
                                //company.categories = unit.categories;
                                //else company.subcompanies.Add(unit.unitname); I don't believe there are any or ever will be any reason for triply nested companies
                            }
                        }
                    }
                }
                companies[i] = company;
            }
        }
        return companies;
    }

    public static string findUnitNameFilePath(unit unit, entities entities)
    {
        string corenne = "";

        string lowername = unit.unitname.ToLower();
        string transport = unit.transport.ToLower();
        string path = getModFile("XML\\GameConstants.xml", entities);
        XmlDocument consts = readModXmlOrMeg("XML\\GameConstants.xml", entities);
        XmlNodeList listsets = consts.DocumentElement.SelectNodes("descendant::ShipNameTextFiles");
        foreach (XmlNode listset in listsets)
        {
            string[] types = ReadWhiteSpaceAsCommas(listset.InnerText);
            if (types.Length > 1)
            {
                for (int i = 0; i + 1 < types.Length; i += 2)
                {
                    string low = types[i].ToLower();
                    if (low == lowername || low == transport)
                    {
                        string namepath = getModFile(RemoveTopLevelFolder(types[i + 1]), entities);
                        if (File.Exists(namepath)) return namepath;
                    }
                }
            }
        }
        return corenne;
    }

    public static string[] findUnitNameFile(unit unit, entities entities)
    {
        string[] corenne = new string[0];
        string namepath = findUnitNameFilePath(unit, entities);
        if (File.Exists(namepath)) return File.ReadAllLines(namepath);
        return corenne;

    }

    public static void readPlanetSpawnTables(entities entities)
    {
        entities.spawnSets.Clear();
        string namepath = getModFile("Scripts\\Library\\UnitSpawnerTables.lua", entities);
        if (namepath != "")
        {
            string[] Lib = File.ReadAllLines(namepath);
            int planetTableReadState = 0;
            foreach (string line in Lib)
            {
                if (planetTableReadState > 0 && line.Contains("="))
                {
                    string[] split = line.Replace("\"", "").Replace("[", "").Replace("]", "").Replace(",", "").Replace(" ", "").Trim().Split('=');
                    int index = entities.spawnSets.FindIndex(s => s.name == split[1]);
                    if (index >= 0) entities.spawnSets[index].planets.Add(split[0]);
                    else
                    {
                        spawnSet nuevo = new spawnSet
                        {
                            name = split[1],
                            planets = new List<string> { split[0] },
                        };
                        entities.spawnSets.Add(nuevo);
                    }
                }
                if (line.Contains("planetTable"))
                {
                    planetTableReadState++;
                    if (planetTableReadState >= 2) return;
                }
            }
        }
    }

    public static string convertProjectileToName(string projectile)
    {
        if (projectile is null) return "";
        string proj = projectile.Replace("Proj_", "").Replace("proj_", "").Replace("ship_", ""); //TODO I'm sure I've missed some colors
        proj = proj.Replace("_Blue", "").Replace("_blue", "");
        proj = proj.Replace("_Red", "").Replace("_red", "");
        proj = proj.Replace("_Green", "").Replace("_green", "");
        proj = proj.Replace("_Yellow", "").Replace("_yellow", "");
        proj = proj.Replace("_Purple", "").Replace("_purple", "");
        proj = proj.Replace("_Silver", "").Replace("_silver", "");
        proj = proj.Replace("_Cyan", "").Replace("_cyan", "");
        proj = proj.Replace("_Gold", "").Replace("_gold", "");

        proj = proj.Replace("_Line2", "").Replace("_line2", "");
        proj = proj.Replace("_Line", "").Replace("_line", "");

        return proj;
    }

    private static List<projectileAccuracyTemplate> LightLaserAccs() //TODO we already have different acc calcs in dev vs public... You can check which is which by looking for changelog presence
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        if(entities.version <= 35 && entities.modid == "rev")
        {
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 1, tiermod = 0.1f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 1, tiermod = 0.1f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 1, tiermod = 0.1f }); //These are clearly wrong, but backwards compatibility and all
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 1, tiermod = 0.1f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 3, tiermod = 0.3f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 3, tiermod = 0.3f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 3, tiermod = 0.3f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 6, tiermod = 0.6f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 10, tiermod = 1f });
        }
        else
        {
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 1, tiermod = 0.1f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 1, tiermod = 0.1f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 3, tiermod = 0.3f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 3, tiermod = 0.3f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 3, tiermod = 0.3f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 3, tiermod = 0.3f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 3, tiermod = 0.3f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 6, tiermod = 0.6f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 10, tiermod = 1f });
        }

        //dev version bugged
        /*ExpectedAccuracy.Add(new projectileAccuracyTemplate {category = "Fighter", accuracy = 1, tiermod = 0.1f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 1, tiermod = 0.1f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 1, tiermod = 0.1f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 1, tiermod = 0.1f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 3, tiermod = 0.3f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 3, tiermod = 0.3f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 3, tiermod = 0.3f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 3, tiermod = 0.3f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 6, tiermod = 0.6f });*/
        return ExpectedAccuracy;
    }

    private static List<projectileAccuracyTemplate> MedLaserAccs()
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 1.5f, tiermod = 0.15f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 1.5f, tiermod = 0.15f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 4.5f, tiermod = 0.45f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 4.5f, tiermod = 0.45f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 4.5f, tiermod = 0.45f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 4.5f, tiermod = 0.45f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 4.5f, tiermod = 0.45f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 7, tiermod = 0.7f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 10, tiermod = 1f });
        return ExpectedAccuracy;
    }

    private static List<projectileAccuracyTemplate> HeavyLaserAccs()
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 2, tiermod = 0.2f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 2, tiermod = 0.2f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 6, tiermod = 0.6f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 6, tiermod = 0.6f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 6, tiermod = 0.6f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 6, tiermod = 0.6f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 6, tiermod = 0.6f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 8, tiermod = 0.8f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 10, tiermod = 1f });
        return ExpectedAccuracy;
    }

    private static List<projectileAccuracyTemplate> LightIonAccs()
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 50, tiermod = 5 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 50, tiermod = 5 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 40, tiermod = 4 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 40, tiermod = 4 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 30, tiermod = 3 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 30, tiermod = 3 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 15, tiermod = 1.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 10, tiermod = 1 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 5, tiermod = 0.5f });
        return ExpectedAccuracy;
    }

    private static List<projectileAccuracyTemplate> MedIonAccs()
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        if (entities.version <= 35)
        {
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 60, tiermod = 6 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 60, tiermod = 6 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 50, tiermod = 5 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 50, tiermod = 5 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 35, tiermod = 3.5f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 35, tiermod = 3.5f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 25, tiermod = 2 }); //The difference
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 10, tiermod = 1 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 5, tiermod = 0.5f });
        }
        else
        {
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 60, tiermod = 6 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 60, tiermod = 6 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 50, tiermod = 5 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 50, tiermod = 5 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 35, tiermod = 3.5f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 35, tiermod = 3.5f });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 20, tiermod = 2 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 10, tiermod = 1 });
            ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 5, tiermod = 0.5f });
        }

        return ExpectedAccuracy;
    }

    private static List<projectileAccuracyTemplate> HeavyIonAccs()
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 70, tiermod = 7 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 70, tiermod = 7 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 60, tiermod = 6 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 60, tiermod = 6 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 40, tiermod = 4 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 40, tiermod = 4 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 25, tiermod = 2.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 10, tiermod = 1 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 5, tiermod = 0.5f });
        return ExpectedAccuracy;
    }

    private static List<projectileAccuracyTemplate> LightTurboAccs()
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 40, tiermod = 4 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 40, tiermod = 4 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 20, tiermod = 2 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 20, tiermod = 2 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 20, tiermod = 2 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 20, tiermod = 2 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 10, tiermod = 1 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 5, tiermod = 0.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 1, tiermod = 0.1f });
        return ExpectedAccuracy;
    }

    private static List<projectileAccuracyTemplate> MedTurboAccs()
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 50, tiermod = 5 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 50, tiermod = 5 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 25, tiermod = 2.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 25, tiermod = 2.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 25, tiermod = 2.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 25, tiermod = 2.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 15, tiermod = 1.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 5, tiermod = 0.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 1, tiermod = 0.1f });
        return ExpectedAccuracy;
    }

    private static List<projectileAccuracyTemplate> HeavyTurboAccs()
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 60, tiermod = 6 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 60, tiermod = 6 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 30, tiermod = 3 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 30, tiermod = 3 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 30, tiermod = 3 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 30, tiermod = 3 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 20, tiermod = 2 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 5, tiermod = 0.5f });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 1, tiermod = 0.1f });
        return ExpectedAccuracy;
    }

    private static List<projectileAccuracyTemplate> ArchaicAccs()
    {
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Fighter", accuracy = 50, tiermod = 5 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Bomber", accuracy = 50, tiermod = 5 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Transport", accuracy = 40, tiermod = 4 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SpaceHero", accuracy = 40, tiermod = 4 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Gunship", accuracy = 30, tiermod = 3 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Corvette", accuracy = 30, tiermod = 3 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Frigate", accuracy = 20, tiermod = 2 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "Capital", accuracy = 10, tiermod = 1 });
        ExpectedAccuracy.Add(new projectileAccuracyTemplate { category = "SuperCapital", accuracy = 5, tiermod = 0.5f });
        return ExpectedAccuracy;
    }

    public static float hpDPS(hardpoint hardpoint, bool suppressQty = false, bool alpha = false, float AOEmult = 1)
    {
        float delay = hardpoint.pulseDelay;
        int nullpulse = 1;
        if (alpha)
        {
            nullpulse = 0; //From one point of view, we have a fencepost error in log dps. From another, it's so interpreted, that's fine. Follow what the formula does for maximum match anyway
            if (hardpoint.pulseCount == 1) delay = 0.1f; //reading -1 when there is only 1 shot is bad
        }
        float reload = hardpoint.recharge + (hardpoint.pulseCount - nullpulse) * delay; //Pulse delay happens one less than pulse count (e.g. only between shot one and two, after shot two is reload)
        if (alpha) reload = (float)Math.Log10(reload);
        float corenne = hardpoint.damageAmount * hardpoint.pulseCount / reload;
        if (hardpoint.blastRadius > 0) corenne *= AOEmult;
        if (!suppressQty) corenne *= hardpoint.quantity;
        return corenne;
    }

    public static float getComplementCP(unit unit, entities entities, bool calced = false, bool spacecalc = true)
    {
        float corenne = 0;
        foreach (garrison_entry gar in unit.garrison)
        {
            if (gar.tech[1])
            {
                float cp = gar.cp;
                if (calced)
                {
                    unit garrison = Entities_ObjectsFirstOrDefault(gar.unitname, entities);
                    if (garrison.unitname == gar.unitname)
                    {
                        if (spacecalc) cp = (float)CalculateSquadronCP(garrison, entities) * gar.squad_size;
                        else
                        {
                            if(garrison.companyunits.Count > 0) cp = (float)CalculateGroundCPfromCompany(garrison, entities);
                            else cp = (float)CalculateGroundCPfromUnit(garrison, entities);
                        }
                    }
                }
                float upfrontcp = cp * gar.upfront[1]; //For debug purposes
                float reserveratio = (float)Math.Pow(0.5, (double)gar.reserve[1] / gar.upfront[1]);
                if (gar.reserve[1] == -1) reserveratio = 0;
                float reservecp = upfrontcp * (1 - reserveratio);
                corenne += upfrontcp + reservecp;
            }
        }
        if (corenne == 0 && unit.garrison_lua.Count > 0) //XML has failed, probably because xml has interdiction mines
        {
            foreach (garrison_lua gar in unit.garrison_lua)
            {
                string type = gar.unitname;
                float mult = 1;
                if (gar.standard) (type, mult) = evaluateStandardFighter(gar.unitname, unit.garrison_native, unit.garrison_native, 0, unit.garrison_flags, new List<string>(), entities);
                else if (gar.random)
                {
                    type = gar.unitname.Replace("_TRIPLE","").Replace("_DOUBLE", "").Replace("_HALF", "").Replace("_THIRD", "");
                    string path = getModFile("Scripts\\Library\\random-fighters\\" + gar.random + ".lua", entities);
                    if(path != "")
                    {
                        string[] split = (File.ReadAllText(path)).Split('\"');
                        if (split.Length > 1) type = split[1];
                    }
                }
                if (gar.tech[0] && (gar.ownerAlias == unit.garrison_native || gar.ownerAlias == "DEFAULT") && gar.ResearchRequired.Count == 0)
                {
                    float cp = gar.cp;
                    if (calced || gar.standard || gar.random) //todo read listed cp in else block
                    {
                        unit garrison = Entities_ObjectsFirstOrDefault(type, entities);
                        if (String.Equals(garrison.unitname, type, StringComparison.OrdinalIgnoreCase))
                        {
                            if (!calced)
                            {
                                cp = garrison.cp;
                            }
                            else
                            {
                                if (spacecalc) cp = (float)CalculateSquadronCP(garrison, entities) * gar.squad_size;
                                else
                                {
                                    if (garrison.companyunits.Count > 0) cp = (float)CalculateGroundCPfromCompany(garrison, entities);
                                    else cp = (float)CalculateGroundCPfromUnit(garrison, entities);
                                }
                            }
                        }
                    }
                    float upfrontcp = cp * gar.upfront; //For debug purposes
                    float reserveratio = (float)Math.Pow(0.5, (double)gar.reserve / gar.upfront);
                    if (gar.reserve == -1) reserveratio = 0;
                    float reservecp = upfrontcp * (1 - reserveratio);
                    corenne += upfrontcp + reservecp;
                }
            }
        }
        return corenne;
    }

    public static int CalculateCrewCost(double length, double crew_efficiency)
    {
        int corenne = (int)Math.Round(Math.Pow(Math.Pow(length / 4, 2) * length, 0.5) / (50 * crew_efficiency) * 1.5);
        int roundto = 1;
        if (corenne > 2000) roundto = 100;
        else if (corenne > 1000) roundto = 50;
        else if (corenne > 200) roundto = 10;
        else if (corenne > 100) roundto = 5;
        corenne = roundto * (int)Math.Round((double)corenne / roundto);
        return corenne;
    }

    public static int CalculateSpaceCost(double cp)
    {
        int unscaledpop = (int)Math.Round(cp / 100); //The difference between cp and round cp is key
        int corenne = 5 * (int)Math.Round((cp + (cp - (unscaledpop * 100))) / 5.0) * 2;
        int threshold = 30000;
        corenne = threshold + (int)((float)(corenne - threshold) * Math.Pow(1.295, -corenne / threshold));

        int roundto = 50;
        if(corenne > 20000) roundto = 1000;
        else if (corenne > 10000) roundto = 500;
        else if (corenne > 5000) roundto = 100;
        corenne = roundto * (int)Math.Round((double)corenne / roundto);
        return corenne;
    }

    public static int CalculateBounty(double cost, int length)
    {
        double corenne = cost * 0.04;
        if (length < 7200) corenne = Math.Pow(cost / 275, 1.5) + 2.5;

        int roundto = 5;
        if (corenne > 1000) roundto = 50;
        else if (corenne > 500) roundto = 25;
        corenne = roundto * (int)Math.Round((double)corenne / roundto);
        return (int)corenne;
    }

    public static int CalculateMaintenance(int buildtime)
    {
        return buildtime * 30 / 50; //Eaw's maintenance perception takes cost, built time, and the maintenance tag into account. Need to cancel out build time to make it purely proportional to cost
    }

    public static int CalculateSpaceBuildTime(double cp, double efficiency)
    {
        int unscaledpop = (int)Math.Round(cp / 100); //Keep sheet rounding intact
        int corenne = (int)Math.Round(unscaledpop * 3.5 * efficiency);// +5;
        if (corenne >= 400) corenne = 400;
        return corenne;
    }

    public static int CalculateSpacePop(double cp, int length)
    {
        int corenne = (int)Math.Round(cp / 100);
        if(corenne > 200 && length > 11000)
        {
            corenne = (int)(200 + (corenne - 200) * Math.Pow(2, (-corenne / 200)));
        }
        return corenne;
    }

    //todo watch for accuracy. But it mostly seems to be DPS calc mismatches. Some of those are caused by different reload rounding on sheet vs game, which are unfixable
    //Also Google sheets, this code, and WolframAlpha rounding slightly differently
    public static double CalculateSpaceCP(double dps, double acctier, double healscore, double hp, string atype, double shield, string stype, double regen, double defensemod, entities entities)
    {
        if (shield < 0) shield = 0;
        if (entities.version > 35)
        {
            double modscale = 1;
            if (entities.modid == "rev") modscale = 4;
            double dpsheal = 1.5 * (dps * (1 + (0.05 * acctier)) + healscore);
            ArmorMods mods = GetArmorMods(stype);
            double modshield = (shield + 1000 * regen / 3) * mods.average;
            mods = GetArmorMods(atype);
            double modhp = hp * mods.average;
            return modscale * Math.Floor(Math.Sqrt(dpsheal * (modshield + modhp))); //todo multiply by defense mod inside sqrt. Change in Tilotny from stats on page too
        }
        else //legacy version
        {
            double modscale = 1;
            if (entities.modid == "rev") modscale = 4;
            double dpsheal = 1.5 * (dps * (1 + (0.05 * acctier)) + healscore);
            ArmorMods mods = GetArmorMods(stype);
            double modshield = (shield + 1000 * regen / 3) * mods.average;
            mods = GetArmorMods(atype);
            double modhp = hp * mods.average;
            return modscale * Math.Floor(Math.Sqrt(dpsheal * (modshield + modhp)));
        }
    }

    public static double CalculateSpaceCPfromUnit(unit unit, float acctier, entities entities)
    {
        if (acctier is float.NaN) acctier = 0; //Don't let missile only units spoils the rest of the CP calcs
        float avgdps = 0;
        foreach (hardpoint hp in unit.consolidatedhps)
        {
            if(hp.damageAmount > 0)
            {
                WeaponMods weap = GetWeaponMods(hp.damageType);
                float dps = hpDPS(hp);
                avgdps += dps * weap.median;
            }
        }

        float healscore = 0;
        ability healable = unit.abilities.FirstOrDefault(s => s.type == "Force_Healing_Ability"); //todo may need to find last instead
        if (healable.recharge > 0)
        {
            healscore = getHealScore(healable);
        }

        return CalculateSpaceCP(avgdps, acctier, healscore, unit.hp, unit.armor_type, unit.shield, unit.shield_type, unit.regen, getDefenseMod(unit), entities);
    }

    public static double CalculateGroundCP(double dps, double hp, string atype, double shield, string stype, double regen, double defensemod, entities entities)
    {
        if (shield < 0) shield = 0;
        if (entities.version > 35)
        {
            ArmorMods mods = GetArmorMods(stype);
            double modshield = (shield) * mods.average; // + 1000 * regen / 3
            mods = GetArmorMods(atype);
            double modhp = hp * mods.average;
            return Math.Floor(2 * Math.Sqrt(dps * (modshield + modhp) * defensemod));
        }
        else //legacy version
        {
            ArmorMods mods = GetArmorMods(stype);
            double modshield = (shield) * mods.average;
            mods = GetArmorMods(atype);
            double modhp = hp * mods.average;
            return Math.Floor(2 * Math.Sqrt(dps * (modshield + modhp) * defensemod));
        }  
    }

    public static double CalculateGroundCPfromUnit(unit unit, entities entities)
    {
        float avgdps = 0;
        foreach (hardpoint hp in unit.consolidatedhps)
        {
            if (hp.damageAmount > 0)
            {
                WeaponMods weap = GetWeaponMods(hp.damageType);
                bool infantrymode = unit.categories.Contains("Infantry") || unit.categories.Contains("LandHero") || unit.categories.Contains("InfantryHero");
                float dps = hpDPS(hp);
                if(!infantrymode && entities.modid != "" && entities.version <= 35) dps = hp.quantity * hp.damageAmount * hp.pulseCount / hp.recharge; //for compatibility reasons, ignore pulse count
                if (entities.version <= 35) avgdps += dps * weap.medianA; //Legacy version bugged calc
                else avgdps += dps * weap.medianA; //TODO median not A. Change in Tilotny from stats on page too
            }
        }

        /*float healscore = 0;
        ability healable = unit.abilities.FirstOrDefault(s => s.type == "Force_Healing_Ability"); //todo may need to find last instead
        if (healable.recharge > 0)
        {
            healscore = getHealScore(healable);
        }*/

        return CalculateGroundCP(avgdps, unit.hp, unit.armor_type, unit.shield, unit.shield_type, unit.regen, getDefenseMod(unit), entities);
    }

    public static double CalculateGroundCPfromCompany(unit company, entities entities)
    {
        double corenne = 0;
        foreach(quantizedObject qo in company.consolidatedUnits)
        {
            unit unit = Entities_ObjectsFirstOrDefault(qo.codename, entities);
            if (unit.unitname == qo.codename) corenne += qo.quantity * CalculateGroundCPfromUnit(unit, entities);
        }
        return corenne;
    }

    public static double CalculateFighterCP(bool bomber, double dps, double bdps, double hp, string atype, double shield, string stype, double regen, double turn, double speed, entities entities)
    {
        double speedadjust = 2; //Use pre-speed rework values for cp calcs
        if (entities.version <= 34 || (entities.version == 35 && entities.modid != "icw")) speedadjust = 0; //Pre unit speed rework

        if (shield < 0) shield = 0;
        if (entities.version > 35)
        {
            if(bomber) return 2 * (Math.Sqrt(dps * (shield * 0.11 + hp * 0.096) * (speed - speedadjust + turn) / 12) + bdps);
            return (Math.Sqrt(dps * (shield * 0.11 + hp * 0.096) * turn/6));
        }
        else //legacy version
        {
            if (bomber) return 2 * (Math.Sqrt(dps * (shield * 0.11 + hp * 0.096) * (speed - speedadjust + turn) / 12) + bdps);
            return (Math.Sqrt(dps * (shield * 0.11 + hp * 0.096) * turn / 6));
        }
    }

    public static double CalculateFighterCPfromUnit(unit unit, entities entities) //also bomber
    {
        float avgdps = 0;
        float bomberdps = 0;
        foreach (hardpoint hp in unit.consolidatedhps)
        {
            if (hp.damageAmount > 0)
            {
                WeaponMods weap = GetWeaponMods(hp.damageType);
                float dps = hpDPS(hp, false, true);
                if (String.Equals(hp.damageType, "DamageS_Bomb", StringComparison.OrdinalIgnoreCase) || String.Equals(hp.damageType, "DamageS_ProtonBomb", StringComparison.OrdinalIgnoreCase) || hp.projectile.ToLower().Contains("proton_rocket"))
                {
                    bomberdps += dps * weap.median * dps * weap.median * 0.005f;
                }
                else avgdps += dps * weap.median;
            }
        }

        return CalculateFighterCP(unit.fightermode == fightermode.bomber, avgdps, bomberdps, unit.hp, unit.armor_type, unit.shield, unit.shield_type, unit.regen, unit.turn, unit.speed, entities);
    }

    public static double CalculateSquadronCP(unit company, entities entities)
    {
        double corenne = 0;
        foreach (quantizedObject qo in company.consolidatedUnits)
        {
            unit unit = Entities_ObjectsFirstOrDefault(qo.codename, entities);
            if (unit.unitname == qo.codename) corenne += qo.quantity * CalculateFighterCPfromUnit(unit, entities);
        }
        return corenne;
    }

    public static double CalculateUnitCPUniversal(unit unit, entities entities)
    {
        double corenne = 0;
        if (isGroundUnit(unit)) corenne = CalculateGroundCPfromUnit(unit, entities);
        if (isFighter(unit)) corenne = CalculateFighterCPfromUnit(unit, entities);
        //if (isSpaceUnit(unit)) CalculateSpaceCPfromUnit(unit, entities);
        return corenne;
    }

    private static (float range, List<projectileAccuracyTemplate> accs) projectileExamine(string projectile, string damageType)
    {//todo check supers on Aggressor and Peltast
        float expectedRange = 0;
        List<projectileAccuracyTemplate> ExpectedAccuracy = new List<projectileAccuracyTemplate>();
        if (projectile is null) return (expectedRange, ExpectedAccuracy);
        string lower = projectile.ToLower();

        bool ultraheavy = (lower.Contains("_ultraheavy") || lower.Contains("_super"));
        bool heavy = (lower.Contains("_heavy"));
        bool light = (lower.Contains("_light"));

        switch (damageType)
        {
            case "DamageS_Laser":
                bool maser = lower.Contains("maser_");
                if (lower.Contains("rapid_"))
                {//masers have different range?
                    if (light)
                    {
                        if (maser) expectedRange = 1800;
                        else expectedRange = 1500;
                        ExpectedAccuracy = LightLaserAccs();
                    }
                    else if (heavy)
                    {
                        if (maser) expectedRange = 2200;
                        else expectedRange = 2000;
                        ExpectedAccuracy = HeavyLaserAccs();
                    }
                    else
                    {
                        if (maser) expectedRange = 2000;
                        else expectedRange = 1750;
                        ExpectedAccuracy = MedLaserAccs();
                    }
                }
                else
                {
                    if (light)
                    {
                        if (maser) expectedRange = 1800;
                        else expectedRange = 1750;
                        ExpectedAccuracy = LightLaserAccs();
                    }
                    else if (heavy)
                    {
                        if (maser) expectedRange = 2200;
                        else expectedRange = 2250;
                        ExpectedAccuracy = HeavyLaserAccs();
                    }
                    else
                    {
                        expectedRange = 2000;
                        ExpectedAccuracy = MedLaserAccs();
                    }
                }
                break;
            case "PD_Ion":
                expectedRange = 1500;
                if(entities.version >= 35) ExpectedAccuracy = LightLaserAccs();
                else ExpectedAccuracy = MedLaserAccs();
                break;
            case "DamageS_Turbolaser":
                if (light)
                {
                    expectedRange = 2500;
                    ExpectedAccuracy = LightTurboAccs();
                }
                else if (ultraheavy)
                {
                    expectedRange = 4000;
                    ExpectedAccuracy = HeavyTurboAccs();
                }
                else if (heavy)
                {
                    expectedRange = 3500;
                    ExpectedAccuracy = HeavyTurboAccs();
                }
                else
                {
                    expectedRange = 3000;
                    ExpectedAccuracy = MedTurboAccs();
                }
                break;
            case "DamageS_TurboIon":
                if (light)
                {
                    expectedRange = 2500;
                    ExpectedAccuracy = LightIonAccs();
                }
                else if (ultraheavy)
                {
                    expectedRange = 4000;
                    ExpectedAccuracy = HeavyIonAccs();
                }
                else if (heavy)
                {
                    expectedRange = 3500;
                    ExpectedAccuracy = HeavyIonAccs();
                }
                else
                {
                    expectedRange = 3000;
                    ExpectedAccuracy = MedIonAccs();
                }
                break;
            case "DamageS_Concussion":
                if (lower.Contains("assault_"))
                {
                    expectedRange = 3500;
                }
                else if (lower.Contains("_sphere"))
                {
                    expectedRange = 2500;
                    ExpectedAccuracy = ArchaicAccs();
                }
                else
                {
                    expectedRange = 2000;
                }
                break;
            case "DamageS_Proton":
                if (lower.Contains("mass_driver"))
                {
                    expectedRange = 3500;
                    ExpectedAccuracy = ArchaicAccs();
                }
                else
                {
                    if(lower.Contains("torpedo_siege_platform")) expectedRange = 3500; //todo: care about the accuracy mods on these?
                    else expectedRange = 2500;
                }
                break;
            case "DamageS_Flechette":
                expectedRange = 1500;
                ExpectedAccuracy = MedLaserAccs();
                break;
        }

        return (expectedRange, ExpectedAccuracy);
        //todo return -1 range if hardpoint doesn't count (engine, grav well, dummy...)
    }

    public static (float range, float acctier) hardpointExamine(unit unit)
    {
        float range = 0;
        float acctier = 0;
        int weaponcount = 0;
        int accweaponcount = 0;

        foreach (hardpoint hp in unit.consolidatedhps)
        {
            string dtype = hp.damageType;
            if (!(hp.text is null) && hp.text.Contains("Anti-Fighter Ion")) dtype = "PD_Ion";
            (float hprange, List<projectileAccuracyTemplate> accs) = projectileExamine(hp.projectile, dtype);

            if(hprange > 0)
            {
                range += (hp.range - hprange) * hp.quantity;
                float tier = 0;
                int tiercount = 0;
                foreach(projectileAccuracyTemplate acc in accs)
                {
                    int id = hp.inaccuracyTypes.FindIndex(s => String.Equals(s, acc.category, StringComparison.OrdinalIgnoreCase));
                    if(id >= 0)
                    {
                        float hpacc = hp.inaccuracyAmounts[id];
                        tier += (acc.accuracy - hpacc) / acc.tiermod; //todo can just use acc/10?
                        tiercount++;
                    }
                }
                if (tiercount > 0)
                {
                    acctier += tier * hp.quantity / tiercount;
                    accweaponcount += hp.quantity;
                }
                weaponcount += hp.quantity;
            }
        }

        range /= weaponcount;
        acctier /= accweaponcount;

        //return unit;
        return (range, acctier);
    }

    public static string FindDescendants(string unitname, List<unit> src, bool furst = true)
    {
        string corenne = "";
        bool first = furst;
        foreach(unit unit in src)
        {
            if(unit.variantbase == unitname)
            {
                if (furst) furst = false;
                else corenne += ", ";
                corenne += unit.unitname;
                corenne += FindDescendants(unit.unitname, src, false);
            }
        }
        if (corenne != "" && first) corenne = "Descendants: " + corenne;
        return corenne;
    }

    public static bool[,] saveIcon(string iconSource, Image image, bool[,] MTDArray, entities entities, string localmod)
    {
        //When setting up ports, use thusly
        //g.DrawImage(entities.MTmaster, new Rectangle(0, 0, icondata.size_x, icondata.size_y), new Rectangle(icondata.origin_x, icondata.origin_y, icondata.size_x, icondata.size_y), GraphicsUnit.Pixel);

        IconData ico = DatParser.GetIconData(iconSource, entities);
        bool replace = false;
        bool inplace_replace = false;
        if (!(ico.id is null)) replace = true;

        //are these are 1 or 0 indexed
        bool found = false;
        int finalx = 0;
        int y = 0;
        if (replace && image.Width == ico.size_x && image.Height == ico.size_y)
        {
            found = true;
            inplace_replace = true;
            finalx = ico.origin_x;
            y = ico.origin_y;
        }
        else
        {
            for (; y < MTDArray.GetLength(1) - image.Height; y++)
            {
                for (int x = 0; x < MTDArray.GetLength(0) - image.Width; x++)
                {
                    bool spotbad = false;
                    if (MTDArray[x, y] == false)
                    {
                        found = true;
                        for (int cy = y; cy < y + image.Height; cy++)
                        {
                            for (int cx = x; cx < x + image.Width; cx++)
                            {
                                if (MTDArray[cx, cy])
                                {
                                    x = cx; //can jump ahead since all examinations before the last cx will fail, but not in y due to the x preferential search algorithm
                                    spotbad = true;
                                    found = false;
                                    break;
                                }
                            }
                            if (spotbad) break; //break out of outer check loop if failed
                        }
                    }
                    if (found)
                    {
                        finalx = x;
                        break; //stop iterating when found
                    }
                }
                if (found) break;
            }
        }
        
        if (!found)
        {
            MessageBox.Show("No room for icon found in MT_Commandbar. Rearrage or make larger in another program.");
            return new bool[0,0];
        }

        if (!inplace_replace)
        {
            for (int fx = finalx; fx < finalx + image.Width; fx++)
            {
                for (int fy = y; fy < y + image.Height; fy++)
                {
                    MTDArray[fx, fy] = true;
                }
            }
        }
        //Todo best practice would be to clear the relevant MTDarray area. But that is rebuilt on restart anyway
        Graphics g = Graphics.FromImage(entities.MTmaster);
        if (replace) g.FillRectangle(new SolidBrush(Color.Black), ico.origin_x, ico.origin_y, ico.size_x, ico.size_y);
        g.DrawImage(image, new Rectangle(finalx, y, image.Width, image.Height));
        System.IO.Directory.CreateDirectory(localmod + "\\Art\\Textures");
        try
        {
            entities.MTmaster.Save(localmod + "\\Art\\Textures\\MT_CommandBar.tga", System.Drawing.Imaging.ImageFormat.Bmp);
        }
        catch
        {
            MessageBox.Show("Error writing to MT_CommandBar.tga. Is another program using it?");
            return new bool[0, 0];
        }
        
        ico.id = iconSource.ToUpper();
        ico.origin_x = finalx;
        ico.origin_y = y;
        ico.size_x = image.Width;
        ico.size_y = image.Height;
        byte[] oldmtdfile = System.IO.File.ReadAllBytes(getModFile("Art\\Textures\\MT_CommandBar.mtd", entities));
        if (replace)
        {
            if (inplace_replace)
            {
                for (int icid = 0; icid < entities.IconData.Count; icid++)
                {
                    if (entities.IconData[icid].id.ToUpper() == ico.id)
                    {
                        int replaceid = 4 + 81 * icid + 64;
                        byte[] byt = DatParser.tobytesLE((uint)entities.IconData.Count);
                        byt = DatParser.tobytesLE((uint)ico.origin_x);
                        for (int i = 0; i < 4; i++)
                        {
                            oldmtdfile[replaceid + i] = byt[i];
                        }
                        replaceid += 4;
                        byt = DatParser.tobytesLE((uint)ico.origin_y);
                        for (int i = 0; i < 4; i++)
                        {
                            oldmtdfile[replaceid + i] = byt[i];
                        }
                        replaceid += 4;
                        byt = DatParser.tobytesLE((uint)ico.size_x);
                        for (int i = 0; i < 4; i++)
                        {
                            oldmtdfile[replaceid + i] = byt[i];
                        }
                        replaceid += 4;
                        byt = DatParser.tobytesLE((uint)ico.size_y);
                        for (int i = 0; i < 4; i++)
                        {
                            oldmtdfile[replaceid + i] = byt[i];
                        }
                        break;
                    }
                }
            }
            return MTDArray;
        }

        entities.IconData.Add(ico);
        entities.IconData.Sort((s1, s2) => s1.id.CompareTo(s2.id));

        byte[] newmtdfile = new byte[oldmtdfile.Length + 81];
        //Array.Copy(oldmtdfile, 4, newmtdfile, 4, oldmtdfile.Length - 4); //Todo: rebuild MTD from scratch so new icons are alphabetized within it
        byte[] bytes = DatParser.tobytesLE((uint)entities.IconData.Count);
        for (int i = 0; i < 4; i++)
        {
            newmtdfile[i] = bytes[i];
        }
        int mtindex = 4;
        for (int ic = 0; ic < entities.IconData.Count; ic++)
        {
            Array.Copy(Encoding.UTF8.GetBytes(entities.IconData[ic].id), 0, newmtdfile, mtindex, entities.IconData[ic].id.Length); //May explicitly need ASCII support instead of trying to extend more
            mtindex += 64;
            bytes = DatParser.tobytesLE((uint)entities.IconData[ic].origin_x);
            for (int i = 0; i < 4; i++)
            {
                newmtdfile[mtindex + i] = bytes[i];
            }
            mtindex += 4;
            bytes = DatParser.tobytesLE((uint)entities.IconData[ic].origin_y);
            for (int i = 0; i < 4; i++)
            {
                newmtdfile[mtindex + i] = bytes[i];
            }
            mtindex += 4;
            bytes = DatParser.tobytesLE((uint)entities.IconData[ic].size_x);
            for (int i = 0; i < 4; i++)
            {
                newmtdfile[mtindex + i] = bytes[i];
            }
            mtindex += 4;
            bytes = DatParser.tobytesLE((uint)entities.IconData[ic].size_y);
            for (int i = 0; i < 4; i++)
            {
                newmtdfile[mtindex + i] = bytes[i];
            }
            mtindex += 4;
            newmtdfile[mtindex] = 1;
            mtindex++;
        }
        File.WriteAllBytes(localmod + "\\Art\\Textures\\MT_CommandBar.mtd", newmtdfile);

        return MTDArray;
    }

    public static List<string> TexturesFromModel(string modelfile, entities entities)
    {
        List<string> corenne = new List<string>();
        string file = File.ReadAllText(modelfile);
        int id = file.IndexOf("Texture");
        while (id >= 0)
        {
            file = file.Substring(id + 10, file.Length - id - 10);
            string texture = "";
            foreach(char c in file)
            {
                if (c == '\0') break;
                else texture += c;
            }
            corenne.Add(texture);
            id = file.IndexOf("Texture");
        }

        return corenne;
    }

} //End of function

public struct MEGentry
{
    public string filename;
    public int hash;
    public int MEGid;
    public int startindex;
    public int length;
}

public struct projectile
{
    public string name;
    public string variantof;
    public string damageType;
    public float damageAmount;
    public float blastRadius;
    public float speed;
    public float turn;
    public bool shieldpierce;

    public override string ToString()
    {
        return name;
    }
}

public struct projectileAccuracyTemplate
{
    public string category;
    public float accuracy;
    public float tiermod;
}
public struct hardpoint
{
    public string name;
    public string text;
    public string projectile;
    public string damageType;
    public string hpType;
    public string firesound;
    public string diesound;
    public string datafile;
    public int quantity;
    public bool targetable;
    public float hp;
    public float damageAmount;
    public float blastRadius;
    public float recharge; //average of max and min
    public float pulseCount;
    public float pulseDelay;
    //public float coneWidth;
    //public float coneHeight;
    public float range;
    public float fullsalvomod; //todo deploy and rocket attack handling
    public List<float> inaccuracyAmounts;
    public List<string> inaccuracyTypes;

    public override string ToString()
    {
        if (range < 0) return quantity.ToString() + "x " + text;
        string proj = SharedFunctions.convertProjectileToName(projectile);
        return quantity.ToString() + "x " + proj.Replace("_", " ") + ": " + pulseCount.ToString() + " / " + recharge.ToString("0.0") + "s / " + range.ToString();
    }
}

public struct quantizedObject
{
    public string codename;
    public string username;
    public int quantity;

    public override string ToString()
    {
        return quantity.ToString() + "x " + username;
    }
}

public struct faction
{
    public string codename;
    public string textname;
    public string luaname;
    public string abbreviation;
    public string ai;
    public string alias;
    public string BTS;
    public bool playable;

    public int[] color;
    public int[] tcolor;
    public int[] lcolor;

    public override string ToString()
    {
        return textname;
    }
}

public enum basicSoundTypes {
    SFXEvent_Select,
    SFXEvent_Move,
    SFXEvent_Fleet_Move,
    SFXEvent_Attack,
    SFXEvent_Guard,
    SFXEvent_Assist_Move,
    SFXEvent_Assist_Attack,
    SFXEvent_Health_Low_Warning,
    SFXEvent_Health_Critical_Warning,
    SFXEvent_Move_Into_Nebula,
    SFXEvent_Move_Into_Asteroid_Field,
    SFXEvent_Engine_Idle_Loop,
    SFXEvent_Engine_Moving_Loop,
    SFXEvent_Engine_Cinematic_Focus_Loop,
    SFXEvent_Damaged_By_Asteroid,
    SFXEvent_Turret_Rotating_Loop,
    Death_SFXEvent_Start_Die,
    SFXEvent_Ambient_Moving,
    Spin_Away_On_Death_SFXEvent_Start_Die,

    SFXEvent_Build_Started, //Usually boilerplate, put last for sorting purposes here and for extracting sound bts
    SFXEvent_Build_Cancelled,
    SFXEvent_Build_Complete,
    SFXEvent_Bombard_Select_Target,
    SFXEvent_Bombard_Incoming,
    SFXEvent_Tactical_Build_Started,
    SFXEvent_Tactical_Build_Complete,
    SFXEvent_Tactical_Build_Cancelled,
    Max //Keep this last 
}

public enum fightermode
{
    not = -1,
    gunship = 0,
    fighter = 1,
    bomber = 2
}

public struct unit
{
    public string variantof;
    public string variantbase;
    public string unitname;
    public string username;
    public string usernameID;
    public string datafile;
    public string elementName;
    public string bombingRunUnit;
    public int cost;
    public int buildtime;
    public int skirmcost;
    public float skirmbuildtime; //Probably none of these are actually ints
    public List<string> affiliations;
    public List<string> fake_affiliations; //Belongs to the faction based on inclusion in spawn scripts, but not given actual affiliation for perfomance reasons. Most heroes after TR 3.5 rely on this
    public int pop;
    public int techlevel;
    public fightermode fightermode;
    public int locked; //A boolean, but there needs to be an indeterminate state for inheritance
    public bool targetablehps;
    public bool hero;
    public bool hpfail;
    public bool nocalc;
    public int namedhero; //Is_Named_Hero only (hero also covers Is_Generic_Hero). 0 = unset, 1 = yes, -1 = no, so variants can inherit
    public int superweaponkiller; //Is_Super_Weapon_Killer, same tri-state as namedhero
    public string uniquespaceunit; //Unique_Space_Unit, used by autoresolve container substitution
    public string uniquegroundunit; //Unique_Ground_Unit
    public string reqstructures;
    public string reqorbit;
    public string reqtemplate;
    public string reqfile;
    public float cp;
    public float maintenance;
    public int percompany;
    public int bounty;
    public string shield_type;
    public string armor_type;
    public string unitclass;
    public string[] planets;
    public string tooltip;
    public string icon;
    public string model;
    public string transport;
    public string garrison_type;
    public string locomotor_type;
    public string container;
    public int crew;
    public int shield;
    public float regen;
    public int hp;
    public int gui_row;
    public int limit_concurrent;
    public int limit_lifetime;
    public int limit_planet;
    public int garrison_slots;
    public int garrison_value;
    public float speed;
    public float min_speed;
    public float accel;
    public float turn;
    public float range;
    public int length;
    public float crew_efficiency;
    public List<string> categories;
    public List<string> flags;
    public List<string> behaviors;
    public List<string> modebehaviors;
    public List<string> variantchain;
    public List<string> terrainMaps;
    public int cost_baseID;
    public int pop_baseID;
    public int crew_baseID;
    public int buildtime_baseID;
    public int skirmcost_baseID;
    public int skirmbuildtime_baseID;
    public int atype_baseID;
    public int stype_baseID;
    public int hp_baseID;
    public int shield_baseID;
    public int regen_baseID;
    public int gui_row_baseID;
    public int concurrent_baseID;
    public int lifetime_baseID;
    public int planetlimit_baseID;
    public int speed_baseID;
    public int min_speed_baseID;
    public int accel_baseID;
    public int turn_baseID;
    public int range_baseID;
    public int lomotor_baseID;
    public int garrisonSlots_baseID;
    public int garrisonValue_baseID;
    public int garrisonType_baseID;
    public int maintenance_baseID;
    public int cp_baseID;
    public int ability_baseID;
    public int unitability_baseID;
    public int hyperspaceSpeed_baseID;
    public int highlight_baseID;
    public int length_baseID;
    public int efficiency_baseID;
    public int bounty_baseID;
    public hardpoint builtin;
    public List<string> companyunits;
    public List<quantizedObject> consolidatedUnits;
    public List<quantizedObject> subcompanies;
    public List<string> spawner_dummies;
    public string office;
    public string corporations; //filters in space
    public List<string> UsedStrucutures;
    public List<string> FullStrucutures;
    public string[] Hardpoints;
    public List<hardpoint> consolidatedhps;
    public int level;
    public int influence;
    public int structid;
    public string BTS;
    public string sortstring;
    public float sortfloat;
    public float hyperspaceSpeed;
    public string highlight;
    public List<ability> abilities;
    public List<unitability> unitabilities;
    public List<garrison_entry> garrison;
    public List<garrison_lua> garrison_lua;
    public string garrison_native;
    public List<string> garrison_flags;
    public string deathAnim;
    public string[] BasicSFXEvents;
    public List<string> SFXEvent_Attack_Hardpoint;
    public List<string> SFXEvent_Attack_Hardpoint_Type;
    public List<string> SFXEvent_Hardpoint_Destroyed;
    public List<string> SFXEvent_Hardpoint_Destroyed_Type;
    public int[] BasicSFXEvents_baseID;
    public List<int> SFXEvent_Attack_Hardpoint_BaseID;
    public List<int> SFXEvent_Hardpoint_Destroyed_BaseID;
    //public string Land_Damage_SFX; Saving until I understand it better
    //public string weather;
    //public string movementclass;
    //public string lua_script;

    public override string ToString()
    {
        if (sortstring == username) return username;
        else if (sortstring != "") return "(" + sortstring + ") " + username;
        else return "(" + sortfloat.ToString("0.###") + ") " + username;
    }
}

public struct sfx
{
    public string name;
    public string displayname;
    public string sourcefile;
    public string[] samples;
    public int minpitch;
    public int maxpitch;

    public override string ToString()
    {
        return displayname;
    }
}

public struct ability
{
    public string name;
    public string type;
    public string activation;
    public string linkedEntity;
    public string sound;
    public string[] applicable_categories;
    public string[] applicable_types;
    public string[] excluded_types;

    public bool genericBool;
    public int stacking;
    public float genericValue;
    public float radius;
    public float minradius;
    public float maxradius;
    public float recharge;
    public float duration;
    public float damageBonus;
    public float speedBonus;
    public float defenseBonus;
    public float shieldBonus;
    public float healthBonus;
    public float absoluteCredits;
    public float percentCredits;
    public float priceReduction;
    public float timeReduction;

    public override string ToString()
    {
       return name;
    }
}

public struct unitability
{
    public string type; //todo get table for default values if alternates are not defined
    public string username; //Alternate_Name_Text
    public string desc; //Alternate_Description_Text
    public string icon; //Alternate_Icon_Name
    public string ability; //GUI_Activated_Ability_Name
    public string sound;
    public string deactivatesound;
    public string linkedEntity;

    public float recharge;
    public float expiration;
    public float selfdamage;
    public float radius;
    public float speedMod;
    public float reloadMod;
    public float shieldMod;
    public float defenseMod;
    public float damageMod;

    public override string ToString()
    {
        return username;
    }
}

public struct garrison_entry
{
    public string unitname;
    public string username;
    public int[] upfront;
    public int[] reserve;
    public float squad_size;
    public float cp;
    public int parsingtech;
    public int parsingupfront;
    public int parsingreserve;
    public fightermode fightermode;
    public bool[] tech;
}

public struct garrison_lua
{
    public string unitname;
    public string username;
    public string ownerAlias;
    public int upfront;
    public int reserve;
    public float squad_size;
    public float cp;
    public fightermode fightermode;
    public bool standard;
    public bool random;
    public bool[] tech;
    public List<string> ResearchRequired;
    public List<string> ResearchForbidden;
    public List<string> HeroesToEnable;
    public List<string> HeroesToDisable;

    public override string ToString()
    {
        return username + ": " + (upfront * squad_size).ToString("0.##") + " / " + (reserve * squad_size).ToString("0.##");
    }
}

public struct container
{
    public string name;
    public string garrison_type;
    public int garrison_value;
}

public struct planet
{
    public string codename;
    public string username;
    public string tooltip;
    public string desc_history;
    public string desc_pop;
    public string desc_fauna;
    public string desc_terrain;
    public string desc_weather;
    public string desc_tactical;
    public string desc_advantage;
    public string groundMap;
    public string spaceMap;
    public string destroyedMap;
    public string sortstring;
    public string variantof;
    public faction owner; //For usage within a GC
    public bool has_ground;
    public bool tradehub;
    public float x_coord;
    public float y_coord;
    public int credits;
    public int destroyed_credits;
    public int pop;
    public int max_starbase;
    public int land_structures;
    public int shipyard;
    public int terrain_id;
    public int sortint;

    public override string ToString()
    {
        if (sortstring == username) return username;
        else if (sortstring != "") return "(" + sortstring + ") " + username;
        else return "(" + sortint.ToString() + ") " + username;
    }
}

public struct tradeRoute
{
    public string name;
    public string[] planets;
}

public struct movieLoop
{
    public string name;
    public string file;
}

public struct highlight
{
    public string name;
    public string texture;
    public string texture2;
    public string rendermode;
    public string shader;

    public override string ToString()
    {
        return name;
    }
}

public enum GCType
{
    Progressive,
    Regional,
    Historical,
    Infinity,
    InfinityLayoutCopy
}

public struct galacticConquest
{
    public string codename;
    public string username;
    public string campaign_set;
    public string desc;
    public string filepath;
    public string[] planets;
    public string[] traderoutes;
    public List<string> factionsPlayable;
    public List<string> campaignNames; //Campaign Name attribute of every XML campaign merged into this entry, parallel to factionsPlayable
    public List<string> factionsPresent;
    public List<string> StoryPlots;
    public List<List<string>> forceOwner; //Minimally just for factions present, then benchmark to saving everything. Properly parse only on GCListboxClick
    public List<List<string>> forceLocation; //May be faster to make an array dimmed to match number of read Starting_Forces
    public List<List<string>> forceType;
    public GCType Type;
    public List<planet> planetObjects;
    public List<tradeRoute> traderouteObjects;

    public override string ToString()
    {
        return username;
    }
}

public class AutoResolveSettings
{
    public float AttritionAllowanceFactor = 0.333333f;
    public float TransportLosses = 0.333333f;
    public float RetreatLoserAttrition = 0.65f;
    public float RetreatWinnerAttrition = 0.50f;
    public float LoserAttrition = 0.80f;
    public float WinnerAttrition = 0.75f;
}

public struct spawnSet
{
    public string name;
    public List<string> planets;
}

public struct entities {
    public static List<string> modpaths = new List<string>();
    public static List<Text_Entry> Text = new List<Text_Entry>();

    public static List<Byte[]> MEGdata = new List<byte[]>();
    public static List<MEGentry> MEGentries = new List<MEGentry>();
    public static List<List<int>> MEGhashes = new List<List<int>>();

    public static List<faction> factions = new List<faction>();

    public static List<projectile> projectiles = new List<projectile>();
    public static List<List<int>> projectilehashes = new List<List<int>>();

    public static List<hardpoint> hardpoints = new List<hardpoint>();
    public static List<List<int>> hardpointhashes = new List<List<int>>(); //Lookups are much better than looping through the list. This setup significantly beat FirstOrDefault(s => s.name == hardpoint); when benchmarked

    public static List<unit> objects = new List<unit>(); //Universal list for initial parsing
    public static List<List<int>> objecthashes = new List<List<int>>();

    public static List<unit> spaceUnits = new List<unit>();
    public static List<unit> groundCompanies = new List<unit>();
    public static List<unit> groundUnits = new List<unit>();
    public static List<unit> fighters = new List<unit>();

    /*public static List<List<int>> spaceUnithashes = new List<List<int>>();
    public static List<List<int>> groundCompanyhashes = new List<List<int>>();
    public static List<List<int>> groundUnithashes = new List<List<int>>();*/

    public static List<unit> spaceHeroes = new List<unit>();
    public static List<unit> heroCompanies = new List<unit>();
    public static List<unit> groundHeroes = new List<unit>();

    public static List<unit> structures = new List<unit>();
    public static List<unit> spaceStructures = new List<unit>();

    /*public static List<List<int>> structurehashes = new List<List<int>>();
    public static List<List<int>> spaceHerohashes = new List<List<int>>();
    public static List<List<int>> heroCompanyhashes = new List<List<int>>();
    public static List<List<int>> groundHerohashes = new List<List<int>>();*/

    public static List<unit> containers = new List<unit>();

    public static List<sfx> sfx = new List<sfx>();

    //public static List<List<int>> containerhashes = new List<List<int>>();

    public static List<string> SpaceArmors = new List<string>();
    public static List<string> SpaceShields = new List<string>();
    public static List<string> GroundArmors = new List<string>();
    public static List<string> GroundShields = new List<string>();

    public static List<string> AllArmors = new List<string>();
    public static List<string> DamageTypes = new List<string>();
    public static List<string> SpaceDamageTypes = new List<string>();
    public static List<string> GroundDamageTypes = new List<string>();
    public static List<string> AllFlags = new List<string>();
    public static List<WeaponMods> ArmorMods = new List<WeaponMods>();
    public static List<ArmorMods> ArmorIndexedMods = new List<ArmorMods>();

    public static List<string> PlanetFiles = new List<string>();
    public static List<planet> Planets = new List<planet>();
    public static float PlanetBounds = 0;
    public static List<string> mapcache = new List<string>();
    public static List<int> terraincache = new List<int>();

    public static List<tradeRoute> Routes = new List<tradeRoute>();
    //public static List<List<int>> Routeshashes = new List<List<int>>();
    public static List<galacticConquest> Conquests = new List<galacticConquest>();

    public static List<string> AllCategories = new List<string>();
    public static List<string> SpaceCategories = new List<string>();
    public static List<string> GroundCategories = new List<string>();
    public static Dictionary<string, ulong> CategoryBitMasks = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);

    public static List<spawnSet> spawnSets = new List<spawnSet>();
    public static List<highlight> highlights = new List<highlight>();
    public static List<movieLoop> movies = new List<movieLoop>();

    public static Bitmap MTmaster;
    public static List<IconData> IconData = new List<IconData>();
    public static AutoResolveSettings AutoResolveSettings = new AutoResolveSettings();

    public static string modid;
    public static float version; //Standardize on TR version, but may need to work in conjuction with modid
    public static string readerrors = "";

    public static List<FavorTrack> FavorTracks = new List<FavorTrack>();
    public static List<CommandStaff> CommandStaffs = new List<CommandStaff>();

    public static List<Specialization> Specializations = new List<Specialization>
    {
        new Specialization{ name = "Air", textID = "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_AIR_COMMAND", categories = "AirSpeeder | AirGunship", units = "" },
        new Specialization{ name = "Fortification", textID = "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_FORTIFICATION", categories = "Structure | SpaceStructure", units = "" },
        new Specialization{ name = "Infantry", textID = "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_INFANTRY", categories = "Infantry | InfantryHero", units = ""  },
        new Specialization{ name = "Small_Ship", textID = "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_SMALL_SHIP", categories = "Frigate | Corvette", units = ""  },
        new Specialization{ name = "Starfighter", textID = "TEXT_TOOLTIP_TRAIT_SPECIALIZATION_STARFIGHTER", categories = "Fighter | Bomber", units = ""  },
        //see also artilery, walker... etc pulling unit lists from relevant heroes in categorizeObjects
    };

    public static CommandTrait[] CommandTraits =
    {
        new CommandTrait{ name = "Force Sensitive", textID = "TEXT_TOOLTIP_TRAIT_COMMAND_FORCE_SENSITIVE", speed = 0.06f, fow = 0.09f},
        new CommandTrait{ name = "Offense Focus", textID = "TEXT_TOOLTIP_TRAIT_COMMAND_OFFENSE_FOCUS", attack = 0.06f},
        new CommandTrait{ name = "Defense Focus", textID = "TEXT_TOOLTIP_TRAIT_COMMAND_DEFENSE_FOCUS", defense = 0.06f},
        new CommandTrait{ name = "Intel Focus", textID = "TEXT_TOOLTIP_TRAIT_COMMAND_INTEL_FOCUS", attack = -0.06f, speed = 0.06f, fow = 0.18f},
        new CommandTrait{ name = "Battle Meditation", textID = "TEXT_TOOLTIP_TRAIT_COMMAND_BATTLE_MEDITATION", attack = 0.09f, defense = 0.09f, speed = 0.09f, fow = 0.18f},
    };
}

public class ArmorMods
{
    public string armorType;
    public List<ArmorMod> WeaponMods;
    public float average;
}

public class WeaponMods
{
    public string weaponType;
    public List<ArmorMod> HpMods;
    public List<ArmorMod> ShieldMods;
    public float median;
    public float medianA;
}

public class ArmorMod
{
    public string armorType;
    public float modifier;
}

public class IconData
{
    public string id;
    public int origin_x;
    public int origin_y;
    public int size_x;
    public int size_y;
}

public class LuaLibrarySegment
{
    public int nesting;
    public int linenumber;
    public int decrement;
    public string fullLine;
    public string comment;
    public string segment;
    public string variable;
    public string value;
}

public class FavorBuildable
{
    public string unit;
    public string username;
    public int threshold;
    public string tag;

    public override string ToString()
    {
        return username + " (" + threshold.ToString() + ")";
    }
}

public class FavorSpawn
{
    public string unit;
    public string username;
    public int threshold;
    public string tag;

    public override string ToString()
    {
        return username + " (" + threshold.ToString() + ")";
    }
}

public class FavorSupport
{
    public string unit;
    public string username;
    public string desc;
    public int value;
    public bool locks;

    public override string ToString()
    {
        return username + " (" + value.ToString() + ")";
    }
}
public class FavorTrack
{
    public string name;
    public string faction;
    public bool integrates;
    public string integratee;
    public string integrateSpeech;
    public int maxFavor;
    public string rename;
    public List<FavorSupport> supports;
    public List<FavorBuildable> buildables;
    public List<FavorSpawn> spawns;
    //public string perception;

    public override string ToString()
    {
        return name;
    }
}

public class CommandStaffer
{
    public string tag;
    public List<string> enable;
    public List<string> disable;
    public unit assign;
    public List<unit> forms;

    public override string ToString()
    {
        return tag;
    }
}

public class CommandStaff
{
    public string name;
    public string faction;
    public List<CommandStaffer> staff;
    public int total_slots;
    public int vacant_limit;
    public unit extra;
    public unit random;

    public override string ToString()
    {
        return name;
    }
}

public class Specialization
{
    public string name; //For dropdowns and Combat_Bonus_Ability/Battlefield_Modifier_Ability blocks
    public string textID;
    public string categories;
    public string units;
    public string subname; //Mando and Garwain and... all use subgroup

    public override string ToString()
    {
        if(name == "Subgroup") return subname;
        return name;
    }
}

public class CommandTrait
{
    public string name;
    public string textID;
    public float attack;
    public float defense;
    public float speed;
    public float fow;

    public override string ToString()
    {
        return name;
    }
}

public static class crcGlobals
{
    public static uint[] crcTable = new uint[256];

    public static void initTable()
    {
        for (uint i = 0; i < 256; i++)
        {
            uint crc = i;
            for (int j = 0; j < 8; j++)
            {
                if ((crc & 1) == 1)
                {
                    crc = (crc >> 1) ^ 0xEDB88320;
                }
                else
                {
                    crc = (crc >> 1);
                }
            }
            crcTable[i] = crc & 0xFFFFFFFF;
        }
    }
}

public class Text_Entry : IComparable<Text_Entry>
{
    public string identifier;
    public string entry;
    public uint crc;

    public static byte[] toBytes(char[] value)
    {
        byte[] corenne = new byte[2 * value.Length];
        for (int i = 0; i < value.Length; i++)
        {
            byte[] temp = BitConverter.GetBytes(value[i]);
            corenne[2 * i] = temp[0];
            corenne[2 * i + 1] = temp[1];
        }
        return corenne;
    }

    public static uint calculateCRC(string id)
    {
        uint check = 0xFFFFFFFF;
        byte[] win1252Bytes = Encoding.Convert(Encoding.Unicode, Encoding.GetEncoding("windows-1252"), toBytes(id.ToCharArray(0, id.Length)));
        for (int j = 0; j < win1252Bytes.Length; j++)
        {
            check = ((check >> 8) & 0x00FFFFFF) ^ crcGlobals.crcTable[(check ^ win1252Bytes[j]) & 0xFF];
        }
        check ^= 0xFFFFFFFF;
        return check;
    }

    public static Text_Entry FromCsv(string csvLine, char delimiter)
    {
        if (csvLine.Length == 0 || !csvLine.Contains(delimiter))
        {
            return new Text_Entry();
        }

        Text_Entry entry = new Text_Entry();
        int firstdelimit = csvLine.IndexOf(delimiter);
        entry.identifier = csvLine.Substring(0, firstdelimit);
        entry.entry = csvLine.Substring(firstdelimit + 1, csvLine.Length - firstdelimit - 1);

        
        entry.crc = calculateCRC(entry.identifier);

        return entry;
    }
    public int CompareTo(Text_Entry other)
    {
        // Numeric sort by crc
        return this.crc.CompareTo(other.crc);
    }
}

class Key_Pair : IComparable<Key_Pair>
{
    public string identifier;
    public string entry;

    public int CompareTo(Key_Pair other)
    {
        // Alphabetize sort by id
        return this.identifier.CompareTo(other.identifier);
    }
}

public static class DatParser
{
    public static byte[] tobytesLE(uint value)
    {
        byte[] corenne = new byte[4];
        corenne[0] = Convert.ToByte(value & 0xff);
        corenne[1] = Convert.ToByte((value & 0xff00) >> 8);
        corenne[2] = Convert.ToByte((value & 0xff0000) >> 16);
        corenne[3] = Convert.ToByte((value & 0xff000000) >> 24);

        return corenne;
    }

    public static int make16(byte[] source, int startindex)
    {
        int corenne;
        corenne = Convert.ToInt32(source[startindex]);
        corenne += Convert.ToInt32(source[startindex + 1]) << 8;

        return corenne;
    }

    public static int make32(byte[] source, int startindex)
    {
        int corenne;
        corenne = Convert.ToInt32(source[startindex]);
        corenne += Convert.ToInt32(source[startindex + 1]) << 8;
        corenne += Convert.ToInt32(source[startindex + 2]) << 16;
        corenne += Convert.ToInt32(source[startindex + 3]) << 24;

        return corenne;
    }

    static string readentry(byte[] source, int startindex, int length)
    {
        byte[] entrybytes = new byte[2 * length];
        for (int i = 0; i < 2 * length; i++)
        {
            entrybytes[i] = source[startindex + i];
        }

        return System.Text.Encoding.Unicode.GetString(entrybytes);
    }

    static string readid(byte[] source, int startindex, int length)
    {
        byte[] entrybytes = new byte[length];
        for (int i = 0; i < length; i++)
        {
            entrybytes[i] = source[startindex + i];
        }

        return System.Text.Encoding.GetEncoding("windows-1252").GetString(entrybytes);
    }

    public static List<IconData> ReadMTD(entities entities)
    {
        List<IconData> corenne = new List<IconData>();
        string source = "Art\\Textures\\MT_CommandBar.mtd";
        byte[] mtdfile;
        string filesource = SharedFunctions.getModFile("Art\\Textures\\MT_CommandBar.mtd", entities);
        if(filesource != "") mtdfile = System.IO.File.ReadAllBytes(filesource);
        else mtdfile = SharedFunctions.getFileFromMegs(source, entities);

        int total_entries = make32(mtdfile, 0);
        for (int index = 4; index < total_entries*81+4; index+=5) //cover last 32 bit and 8 bit alpha boolean
        {
            IconData ico = new IconData();
            for(int i = index; i<index+64; i++)
            {
                if(mtdfile[i] == 0) break;
                ico.id += (char)mtdfile[i];
            }
            index += 64;
            ico.origin_x = make32(mtdfile, index);
            index += 4;
            ico.origin_y = make32(mtdfile, index);
            index += 4;
            ico.size_x = make32(mtdfile, index);
            index += 4;
            ico.size_y = make32(mtdfile, index);
            //index += 4;
            corenne.Add(ico);
        }

        return corenne;
    }

    public static IconData GetIconData(string id, entities entities)
    {
        foreach(IconData i in entities.IconData)
        {
            if (i.id.ToUpper() == id.ToUpper()) return i;
        }
        return new IconData();
    }
    public static List<Text_Entry> ReadDat(string source, char delimiter, int sorttype)
    {
        List<Text_Entry> entries = new List<Text_Entry>();
        if (!File.Exists(source))
        {
            Console.WriteLine("File " + source + " not found");
            return entries;
        }

        byte[] datfile = System.IO.File.ReadAllBytes(source);

        int total_entries = make32(datfile, 0);
        int index = 4;

        int[] textlength = new int[total_entries];
        int[] idlength = new int[total_entries];

        for (int i = 0; i < total_entries; i++)
        {
            Text_Entry nuevo = new Text_Entry();
            nuevo.crc = (uint)make32(datfile, index);
            entries.Add(nuevo);
            index += 4;
            textlength[i] = make32(datfile, index);
            index += 4;
            idlength[i] = make32(datfile, index);
            index += 4;
        }
        for (int i = 0; i < total_entries; i++)
        {
            entries[i].entry = readentry(datfile, index, textlength[i]);
            index += 2 * textlength[i];
        }
        for (int i = 0; i < total_entries; i++)
        {
            entries[i].identifier = readid(datfile, index, idlength[i]);
            index += idlength[i];
        }

        if (sorttype == 1)
        {
            for (int i = 0; i < total_entries; i++)
            {
                string temp = entries[i].identifier;
                entries[i].identifier = entries[i].entry;
                entries[i].entry = temp;
            }
        }

        if (sorttype != 2)
        {
            entries.Sort();
        }

        if (sorttype == 1)
        {
            for (int i = 0; i < total_entries; i++)
            {
                string temp = entries[i].identifier;
                entries[i].identifier = entries[i].entry;
                entries[i].entry = temp;
            }
        }

        return entries;
    }


    public static void compileDat(List<Text_Entry> Entries, string outFile)
    {
        uint total_entries = (uint)Entries.Count;

        File.Delete(outFile);
        List<byte> datfile = new List<byte>();


        byte[] bytes = tobytesLE(total_entries);
        for (int i = 0; i < 4; i++)
        {
            datfile.Add(bytes[i]);
        }


        for (int i = 0; i < total_entries; i++)
        {
            byte[] crcbytes = tobytesLE(Entries[i].crc);
            for (int j = 0; j < 4; j++)
            {
                datfile.Add(crcbytes[j]);
            }
            crcbytes = tobytesLE(Convert.ToUInt32(Entries[i].entry.Length));
            for (int j = 0; j < 4; j++)
            {
                datfile.Add(crcbytes[j]);
            }
            crcbytes = tobytesLE(Convert.ToUInt32(Entries[i].identifier.Length));
            for (int j = 0; j < 4; j++)
            {
                datfile.Add(crcbytes[j]);
            }
        }

        for (int i = 0; i < total_entries; i++)
        {
            byte[] letters = Encoding.Convert(Encoding.Unicode, Encoding.Unicode, Text_Entry.toBytes(Entries[i].entry.ToCharArray(0, Entries[i].entry.Length)));
            for (int j = 0; j < letters.Length; j++)
            {
                datfile.Add(Convert.ToByte(letters[j]));
            }
        }

        for (int i = 0; i < total_entries; i++)
        {
            byte[] letters = Encoding.Convert(Encoding.Unicode, Encoding.GetEncoding("windows-1252"), Text_Entry.toBytes(Entries[i].identifier.ToCharArray(0, Entries[i].identifier.Length)));
            for (int j = 0; j < letters.Length; j++)
            {
                datfile.Add(Convert.ToByte(letters[j]));
            }
        }


        System.IO.File.WriteAllBytes(outFile, datfile.ToArray());
    }
}
