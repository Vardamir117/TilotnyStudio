using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.IO;
using System.Xml;
using static SharedFunctions;
using System.Globalization;
using System.Threading;

//advanced mode
//only add to spawns sets if the object has a lua file
//Removing units from Yevetha breaks things

//Make templates useable units? Not sure how to supply file contents. Being able to copy units from FotR to TR would handle Pelta Assault and such fine anyway

//How to add reading mods directly to the launch args? Break backwards compatibility? Add Tilotfile to high level stack?

//automagically remove debug

//On search, retain selected unit

//Move Tilotny to main folder?

//todo *path for a unit's source file means it's in the megs. Might want to do something with that eventually

//todo: function to strip out illegal chars from new mod folder/mod files
//Todo. If Submod_units exists, default dropdown to it. If not, default new file on and set to such

//TODO - generalize lua reading functions a lot
//tooltips everywhere
//Todo: Thorn's crash reports - test on not debug, give Proteus Comms BC. Game was probably running at the time
//.Save() should always be ConvertMainPathToMod, never with GetExtantPath/getModFile and certainly never without a wrapper on the path
//TODO try to autodetect local mods. Try to pull mod from json? Else enable dropdown
//TODO enable cheats?

//todo create infantry companies from squads including remixes
//https://github.com/bmk10/TGASharpLib-master-C--Convert-.tga-filetype-Targa-for-noise-3d-texture-game-2d-material-import
//https://github.com/alexgreenalex/tgasharplib

/* Sets affiliations on unit company and units in company, sets tech level to 0, sets build initially locked to no,
* determines corresponding required structures and sets according to them/user preference, handles filter prereqs,
* preserves corporation prereqs, handles influence, traces required structures back to templates, preserves Hapan House prereqs,
* adds to faction unit rosters (including crew costs), adds to factional bombardment lists, adds or removes from Custom Roster list, 
* recalculates affiliation of Corporation objects
* 
-# Known issues/limitations: The logic to guess ground factories is incomplete and will err on the side of heavy factory. Space is largely complete but may have edge cases

-# Required structures are done on templates when they exist. Attempting to make Munificent and subfaction Munificient use different structures will not work. Structures shared across factions (e.g. Zsinj and Hutt Pirate bases) cannot be enabled separately

-# Some missing data on units cannot be supplied (e.g. Supercruiser has no crew costs and will not cost crew when enabled)

-# The program makes no attempt to understand units affiliated with a faction but locked via script or lack of prereqs. May unlock mission rewards or units relying on build initally locked for early era locks, cannot enable units with scripted locks (e.g. Warlord stromtroopers). Corporations may become buildable on account of mission rewards that are not themselves buildable

-# Hapan House and corporation prereqs may not be edited

allow infantry hardpoints to be swapped for any with the same attachment bone
*/

namespace TilotnyStudio
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();

            AppDomain currentDomain = AppDomain.CurrentDomain;
            currentDomain.UnhandledException += new UnhandledExceptionEventHandler(MyHandler);
        }

        static void MyHandler(object sender, UnhandledExceptionEventArgs args)
        {
            Exception e = (Exception)args.ExceptionObject;
            Console.WriteLine("MyHandler caught : " + e.Message);
            Console.WriteLine("Runtime terminating: {0}", args.IsTerminating);
        }

        private void populateModPage()
        {
            ModListBox.Items.Clear();
            if (!Directory.Exists(globals.localmodpath))
            {
                Directory.CreateDirectory(globals.localmodpath);
            }
            var directories = Directory.GetDirectories(globals.localmodpath);
            globals.SourceModName = LastFolderOrFile(UpOneFolder(globals.modpaths[0]));

            foreach (string directory in directories)
            {
                if (File.Exists(directory + "\\Tilotny"))
                {
                    if (ShowAllModsCheckBox.Checked)
                    {
                        ModListBox.Items.Add(LastFolderOrFile(directory));
                    }
                    else
                    {
                        string modid = File.ReadAllLines(directory + "\\Tilotny")[0];
                        if (modid == globals.SourceModName)
                        {
                            ModListBox.Items.Add(LastFolderOrFile(directory));
                        }
                    }
                    
                }
            }

            if (!globals.devmode)
            {
                entities.modpaths.Clear();
                foreach (string modpath in globals.modpaths) entities.modpaths.Add(modpath);
            }
            parsemodid(entities);

            if (entities.modid == "icw")
            {
                VersionComboBox.SelectedIndex = 0;
            }
            else if (entities.modid == "fotr")
            {
                VersionComboBox.SelectedIndex = 1;
            }
            else if (entities.modid == "rev")
            {
                VersionComboBox.SelectedIndex = 2;
            }
            //todo IR
            else
            {
                VersionComboBox.Enabled = true;
                MessageBox.Show("Warning: Tilotny is intended for use with Empire at War Expanded. Unexpected behavior may result if you use it with these arguments");
            }
        }

        private void devModeOn(bool greaterdev = false)
        {
            globals.devmode = true;
            globals.greaterdevmode = greaterdev;
            //globals.allplanets = devChoice.allplanet;
            tabHidePanel.Visible = false;
            ModListBox.Enabled = false;
            button1.Enabled = false;
            CopyModButton.Enabled = false;
            DeleteButton.Enabled = false;
            ModStackButton.Enabled = false;
            CalcCPForAllButton.Visible = greaterdev;

            LaunchModButton.Enabled = true;
            for (int i = 0; i<globals.modpaths.Count - 1; i++) LaunchOptionsIndicator.Text += "Modpath=Mods\\" + LastFolderOrFile(UpOneFolder(UpOneFolder(globals.modpaths[i]))) + "\\" + LastFolderOrFile(UpOneFolder(globals.modpaths[i])) + " ";
            LaunchOptionsIndicator.Text += "Modpath=Mods\\" + LastFolderOrFile(UpOneFolder(globals.modpaths[globals.modpaths.Count - 1]));
            ModNameLabel.Text = "Dev Mode: " + LastFolderOrFile(UpOneFolder(globals.modpaths[0]));

            entities.modpaths = globals.modpaths;
            globals.LocalMod = entities.modpaths[0];
            tabControl1.SelectedIndex = 2;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            //tabPage2.Enabled = false;
            tabHidePanel.Size = new System.Drawing.Size(1000, tabHidePanel.Size.Height);
            string exePath = AppContext.BaseDirectory;
            //For debugging dev mode
            //exePath = "C:\\Program Files (x86)\\Steam\\steamapps\\common\\Star Wars Empire at War\\corruption\\Mods\\Imperial_Civil_War\\Data\\Tilotny\\";

            string[] args = Environment.GetCommandLineArgs();
            if (args.Length > 1)
            {
                string[] split = args[1].Split(';');
                for (int i = 0; i < split.Length; i++)
                { //First arg is exe, second is semicolon delimited mod args
                    if (split[i].Contains("-autopen")) globals.autopen = true;
                    else globals.modpaths.Add(split[i]);
                }
                if (globals.autopen) devModeOn(true);
            }
            int nested = exePath.Count(s => s == '\\');
            //Run on real mod data from the debugger
            if (File.Exists("debugpaths.cfg"))
            {
                string[] lines = File.ReadAllLines("debugpaths.cfg");
                globals.localmodpath = lines[0];
                globals.steammodpath = lines[1];

                for (int i = 2; i < lines.Length; i++) globals.modpaths.Add(lines[i]);

                if (globals.modpaths[0].Contains("Imperial_Civil_War")) devModeOn(true);
            }
            else if (nested > 4)
            {
                string localmodtest = UpOneFolder(UpOneFolder(UpOneFolder(UpOneFolder(UpOneFolder(exePath)))));
                string modfolder = UpOneFolder(UpOneFolder(exePath));
                if (File.Exists(localmodtest + "\\StarWarsG.exe"))
                {
                    globals.localmodpath = UpOneFolder(UpOneFolder(modfolder));
                    globals.steammodpath = UpOneFolder(UpOneFolder(UpOneFolder(localmodtest))) + "\\workshop\\content\\32470";
                    if (globals.modpaths.Count == 0)
                    {
                        if (Directory.Exists(modfolder + "\\..\\TR") && Directory.Exists(modfolder + "\\..\\FotR") && Directory.Exists(modfolder + "\\..\\CoreSaga") && Directory.Exists(modfolder + "\\..\\Rev"))
                        {
                            DevChoice devChoice = new DevChoice();
                            devChoice.basepath = UpOneFolder(modfolder);
                            devChoice.ShowDialog();

                            globals.modpaths = devChoice.args;
                            devModeOn(true);
                        }
                        else globals.modpaths.Add(modfolder);
                    }
                }
                else
                {
                    localmodtest = UpOneFolder(UpOneFolder(localmodtest)) + "\\common\\Star Wars Empire at War\\corruption";
                    if (File.Exists(localmodtest + "\\StarWarsG.exe"))
                    {
                        if (globals.modpaths.Count == 0) globals.modpaths.Add(modfolder);
                        globals.steammodpath = UpOneFolder(UpOneFolder(modfolder));
                        globals.localmodpath = localmodtest + "\\Mods";
                    }
                    else
                    {
                        MessageBox.Show("Could not locate data files. Please place in the data folder of a Steam Workshop or local mod for Empire at War");
                        this.Close();
                    }
                }
            }

            SkirmishListBox.SelectedIndex = 0;
            populateModPage();

            foreach (CommandTrait cmd in entities.CommandTraits)
            {
                Command1ComboBox.Items.Add(cmd);
                Command2ComboBox.Items.Add(cmd);
            }
        }

        public static entities entities = new entities();

        public static class globals
        {
            public static List<string> modpaths = new List<string>(); //Almost the same as entities.modpaths, but the part held constant while the local mod being edited changes
            public static string localmodpath = "";
            public static string steammodpath = "";
            //1125571106 1976399102 3417277973 TR FotR Rev if it isn't really obvious
            //public static string SourceMod = "C:\\Program Files (x86)\\Steam\\steamapps\\workshop\\content\\32470\\1976399102\\Data";
            public static string SourceModName = "1976399102";
            public static string ModFolder = "";
            public static string LocalMod = "";
            public static string LocalModName = "";
            public static bool unitsloaded = false;
            public static bool devmode = false; //No Tilotny mod: write directly to the highest priority in the satck
            public static bool greaterdevmode = false; //EaWX dev mode with some extra features (E.G. write to the original source file anywhere in the stack)
            public static bool autopen = false;

            public static List<playablefaction> playablefactions = new List<playablefaction>(); //Playable factions only
            public static List<string> allfactories = new List<string>();

            public static List<Text_Entry> Text = new List<Text_Entry>();

            public static string ContentLoaderPath = "";
            public static CultureInfo UIculture = Thread.CurrentThread.CurrentCulture;

            public static List<int> categories = new List<int>();
            public static bool[,] MTDArray;
            public static bool MTDtga;

            public static bool NewHeroGroundMode = false;
            public static List<string> Transports = new List<string>();
            public static List<string> AdminTransports = new List<string>();
        }

        public struct classlabel
        {
            public string id;
            public string clss;

            public override string ToString()
            {
                return clss;
            }
        }

        public static class algorithm_data
        {
            public static int level2crew = 0;
            public static int level2shield = 0;
            public static int level3crew = 0;
            public static int level3shield = 0;
            public static int level4crew = 0;
            public static int level4shield = 0;
        }

        private string RemoveIllegalFinenameChars(string filename)
        {
            return filename.Replace(" ", "_").Replace(".", "").Replace("\\", "").Replace("/", "").Replace(":", "").Replace("*", "").Replace("?", "").Replace("\"", "").Replace("<", "").Replace(">", "").Replace("|", "");
        }

        private string GetExtantPath(string MainPath) //todo these all need to be replaced with submod stacking support
        {
            string ModPath = ConvertMainPathToMod(MainPath, true);
            if (File.Exists(ModPath))
            {
                return ModPath;
            }
            return MainPath;
        }

        private string ConvertMainPathToMod(string MainPath, bool suppress_creation = false, bool keepdata = false)
        {
            if (globals.greaterdevmode) return MainPath;
            int start = MainPath.IndexOf("\\Data\\") + 5; //5 being the length of Data\
            if (keepdata) start -= 5;
            string ModPath = globals.LocalMod + MainPath.Substring(start, MainPath.Length - start);
            //Make sure the folder exists
            if (!suppress_creation)
            {
                System.IO.Directory.CreateDirectory(UpOneFolder(ModPath));
            }
            return ModPath;
        }

        private string[] LoadText()
        {
            return File.ReadAllLines(globals.LocalMod+ "\\Text\\Submod_text.txt");
        }

        private string[] SetTextID(string[] lines, string ID, string value)
        {
            int oldid = entities.Text.FindIndex(x => x.identifier == ID);
            Text_Entry old;
            if(oldid >= 0)
            {
                old = entities.Text[oldid];
                if (old.entry == value) return lines;
            }
            else
            {
                old = new Text_Entry {
                    identifier = ID,
                    crc = Text_Entry.calculateCRC(ID),
                };
            }
            old.entry = value;
            if (oldid >= 0) entities.Text[oldid] = old;
            else entities.Text.Add(old);
            for (int i = 0; i < lines.Length; i++)
            {
                string leading = lines[i].Substring(0, lines[i].IndexOf(","));
                if (leading == ID)
                {
                    lines[i] = ID + "," + value;
                    return lines;
                }
            }
            lines = lines.Append(ID + "," + value).ToArray();

            return lines;
        }
        private void SaveText(string[] lines)
        {
            File.WriteAllLines(globals.LocalMod + "\\Text\\Submod_text.txt", lines);
            entities.Text.Sort((s1, s2) => s1.crc.CompareTo(s2.crc));
            DatParser.compileDat(entities.Text, ConvertMainPathToMod("\\Data\\Text\\MasterTextFile_ENGLISH.dat"));
            //System.Diagnostics.Process.Start("cmd.exe", "/K cd \""+globals.LocalMod + "\\Text \" " + globals.LocalMod + "\\Text\\alphabetize-and-build.bat\"");
            //string path = "\"" + globals.LocalMod + "\\Text\\datassembler.exe\"";
            //string arg = "/b \"" + globals.LocalMod + "\\Text\\MasterTextFile_ENGLISH.txt\" -r:\"" + globals.LocalMod + "\\Text\\Submod_text.txt\"";
            //System.Diagnostics.Process.Start("\"" + globals.LocalMod + "\\Text\\datassembler.exe\"", "/b \"" + globals.LocalMod + "\\Text\\MasterTextFile_ENGLISH.txt\" \"" + globals.LocalMod + "\\Text\\MasterTextFile_ENGLISH.dat\" -r:\"" + globals.LocalMod + "\\Text\\Submod_text.txt\"");
        }

        public struct playablefaction
        {
            public string factionname;
            public string facingname;
            public string altshipyard; //Pirate base, ship market - if a unit has this as a prereq, do not use defaults
            public string altshipyard2; //Super pirate base
            public string level42shipyard; //Rancor Base, Star Forge Relay - a prereq unless alt is used
            public bool parallelshipyards; //Hapan shipyards - all shipyards on by default
            public List<string> offices; //Hapans ruining everything :(

            public List<string> factories;
            public List<string> shipyards;
            public List<string> specialfactories; //Droid factory, alchemical - only units with this as a prereq are placed here, else defer to:
            public List<string> specialfactorydefers; //Go here instead of special if deferred
            public int rank;
        }

        private void parseStructuresAndFactions(List<string> files)
        {
            List<string> HapanOffices = new List<string>();
            foreach (string file in files)
            {
                XmlDocument doc = new XmlDocument();
                doc.PreserveWhitespace = true;
                doc.Load(getModFile(file, entities));
                XmlNode root = doc.DocumentElement;

                XmlNodeList structures = root.SelectNodes("*");

                foreach (XmlNode unit in structures)
                {
                    string name = unit.Attributes[0].Value;
                    XmlNode IHateHapes = unit.SelectSingleNode("descendant::Variant_Of_Existing_Type");
                    if (!(IHateHapes is null))
                    {
                        XmlNode SoMuchForJustThem = IHateHapes.LastChild;
                        if (!(SoMuchForJustThem is null))
                        {
                            if (SoMuchForJustThem.Value == "Hapan_Royal_Office") HapanOffices.Add(name);
                        }
                    }
                    XmlNode value = unit.SelectSingleNode("descendant::Affiliation");
                    if (!(value is null))
                    {
                        XmlNode aff = value.LastChild;
                        if (!(aff is null))
                        {
                            string[] split = fullTrim(aff.Value).Split(',');
                            foreach (string affil in split)
                            {
                                if (affil == "Independent_Forces" || affil == "Warlords") break; //Don't need to worry about these massive edge cases that can't build anyway
                                string facname = affil;
                                playablefaction faction = new playablefaction();
                                bool newf = true;
                                bool newinfo = false;
                                faction.factionname = facname;
                                faction.facingname = affil; //TODO get user facing name
                                faction.specialfactories = new List<string>();
                                faction.specialfactorydefers = new List<string>();
                                faction.parallelshipyards = false;
                                faction.level42shipyard = "";
                                faction.altshipyard = "";
                                faction.altshipyard2 = "";
                                foreach (playablefaction fac in globals.playablefactions)
                                {
                                    if (fac.factionname == facname)
                                    {
                                        faction = fac;
                                        newf = false;
                                    }
                                }
                                if (newf)
                                {
                                    faction.factories = new List<string>();
                                    faction.shipyards = new List<string>();
                                    faction.offices = new List<string>();
                                }
                                if (!name.Contains("Template") && !name.Contains("GroundWar") && (name.Contains("_Barracks") && !name.Contains("Secondary_Barracks") || name.Contains("_Vehicle_Factory")))
                                {
                                    faction.factories.Add(name);
                                    newinfo = true;
                                }
                                else if (name.Contains("_Shipyard"))
                                {
                                    faction.shipyards.Add(name);
                                    newinfo = true;
                                }
                                else if (name.Contains("_Office"))
                                {
                                    faction.offices.Add(name);
                                    newinfo = true;
                                }
                                if (newf && newinfo && facname != "WARLORDS") globals.playablefactions.Add(faction);
                            }
                        }
                    }
                }
            }

            for (int i = globals.playablefactions.Count-1; i >= 0; i--)
            {
                if (globals.playablefactions[i].shipyards.Count == 0 || globals.playablefactions[i].factories.Count == 0) globals.playablefactions.RemoveAt(i);
            }
            if(HapanOffices.Count > 0)
            {
                foreach (playablefaction faction in globals.playablefactions)
                {
                    if (faction.factionname == "Hapes_Consortium")
                    {
                        foreach (string office in HapanOffices)
                        {
                            faction.offices.Add(office);
                        }
                        break;
                    }
                }
            }

            //Sort faction to match xml list, though do not add in nonplayables
            XmlDocument facs = new XmlDocument();
            facs.PreserveWhitespace = true;
            facs.Load(getModFile("XML\\Factions.xml", entities));
            XmlNode facroot = facs.DocumentElement;

            var factions = facroot.SelectNodes("descendant::Faction");
            int rank = 0;

            FactionFilterListBox.BeginInvoke(new Action(() => FactionFilterListBox.Items.Clear()));
            NewHeroAffilListBox.BeginInvoke(new Action(() => NewHeroAffilListBox.Items.Clear()));
            foreach (XmlElement faction in factions)
            {
                rank += 1;
                string facname = faction.GetAttribute("Name");
                for(int i=0;i< globals.playablefactions.Count; i++)
                {
                    playablefaction facstruct = globals.playablefactions[i];
                    if (facname == facstruct.factionname)
                    {
                        facstruct.rank = rank;
                        globals.playablefactions[i] = facstruct;
                        break;
                    }
                }
                FactionFilterListBox.BeginInvoke(new Action(() => FactionFilterListBox.Items.Add(facname)));
                NewHeroAffilListBox.BeginInvoke(new Action(() => NewHeroAffilListBox.Items.Add(facname)));
            }
            globals.playablefactions.Sort((s1, s2) => s1.rank.CompareTo(s2.rank));

            SetAffilMods();

            while (UnitAffilPanel.Controls.Count > 0)
            {
                foreach (Control tokill in UnitAffilPanel.Controls)
                {
                    UnitAffilPanel.BeginInvoke(new Action(() => UnitAffilPanel.Controls.Remove(tokill)));
                }
            }

            for (int i = 0; i < globals.playablefactions.Count; i++)
            {
                int basey = 120 * i;
                playablefaction faction = globals.playablefactions[i];
                string name = faction.factionname;

                var check = new CheckBox();
                check.Location = new Point(10, basey);
                check.Text = faction.facingname;
                check.Tag = name;
                check.Width = 220;
                UnitAffilPanel.BeginInvoke(new Action(() => UnitAffilPanel.Controls.Add(check)));

                var list = new ListBox();
                list.Location = new Point(250, basey);
                list.Text = faction.facingname;
                list.Tag = name;
                list.Width = 250;
                list.SelectionMode = SelectionMode.MultiExtended;
                foreach (string shipyard in faction.shipyards)
                {
                    list.Items.Add(shipyard);
                }
                UnitAffilPanel.BeginInvoke(new Action(() => UnitAffilPanel.Controls.Add(list)));
            }
        }

        private void parsePrereqs(List<unit> unitset, bool space)
        {
            for (int i = 0; i < unitset.Count; i++)
            {
                unit unit = unitset[i];
                /*if (unit.unitname == "Galney_House_Guard_Company") //The fastest way to examine a specific unit in debug
                {
                    bool visible = false;
                }*/
                unit.UsedStrucutures = new List<string>();
                unit.FullStrucutures = new List<string>();
                string[] structures = fullTrim(unit.reqstructures.Replace(",", "|")).Split('|');
                bool firstcorp = true;
                unit.level = 0;
                unit.influence = -1;
                unit.corporations = "";
                unit.office = "";
                foreach (string structure in structures)
                {
                    if (globals.allfactories.Contains(structure))
                    {
                        unit.UsedStrucutures.Add(structure);
                    }
                    if (space)
                    {
                        if (structure.Contains("Category_Dummy") && !structure.Contains("AI_Category_Dummy")) unit.corporations = structure;
                    }
                    else
                    {
                        if (structure.Contains("_HQ") || structure.Contains("_Capital") || structure == "Jedi_Ground_Barracks" || structure == "Dark_Empire_Cloning_Facility")
                        {
                            if (firstcorp)
                            {
                                firstcorp = false;
                                unit.corporations = "";
                            }
                            else unit.corporations += " | ";
                            unit.corporations += structure;
                        }
                        if (structure.Contains("_Office") && unit.office == "") unit.office = structure;
                    }
                    /* if (structure.Contains("INFLUENCE_")) //Moved to shared untemplate
                    {
                        int temp = 0;
                        if (structure.Contains("ONE")) temp = 1;
                        else if (structure.Contains("TWO")) temp = 2;
                        else if (structure.Contains("THREE")) temp = 3;
                        else if (structure.Contains("FOUR")) temp = 4;
                        else if (structure.Contains("FIVE")) temp = 5;
                        else if (structure.Contains("SIX")) temp = 6;
                        else if (structure.Contains("SEVEN")) temp = 7;
                        else if (structure.Contains("EIGHT")) temp = 8;
                        else if (structure.Contains("NINE")) temp = 9;
                        else if (structure.Contains("TEN")) temp = 10;
                        if (unit.influence <= 0 || unit.influence > temp) unit.influence = temp;
                    } */
                }
                
                foreach (string structure in unit.UsedStrucutures)
                {
                    if (space)
                    {
                        int temp = 0;
                        if (structure.Contains("One")) temp = 1;
                        else if (structure.Contains("Two")) temp = 2;
                        else if (structure.Contains("Three")) temp = 3;
                        else if (structure.Contains("Four")) temp = 4;
                        if (unit.level <= 0 || unit.level > temp) unit.level = temp;
                    }
                    else
                    {
                        if (structure.Contains("Barracks")) unit.level = 1;
                        else if (structure.Contains("Advanced")) unit.level = 4;
                    }
                }
                //Nothing to glean from required structues, must make best guess based on whatever pattern matching I made up
                if(unit.level == 0)
                {
                    if (space)
                    {//Space gets to cheat hard whenever the unit is buildable
                        /* if (unit.corporations == "Non_Capital_Category_Dummy") unit.level = 1; //moved to shared untemplate
                        else if (unit.corporations == "Heavy_Frigate_Category_Dummy") unit.level = 2;
                        else if (unit.corporations == "Capital_Category_Dummy") unit.level = 3;
                        else if (unit.corporations == "Dreadnought_Category_Dummy") unit.level = 4; */

                        if (unit.level == 0)
                        {
                            if (unit.categories.Contains("Corvette"))
                            {
                                unit.level = 1;
                            }
                            else if (unit.categories.Contains("SuperCapital") ||
                                (algorithm_data.level4crew >= 0 && unit.crew >= algorithm_data.level4crew) || (algorithm_data.level4shield >= 0 && unit.shield >= algorithm_data.level4shield))
                            {
                                unit.level = 4;
                            }
                            else if (unit.categories.Contains("Capital") ||
                                (algorithm_data.level3crew >= 0 && unit.crew >= algorithm_data.level3crew) || (algorithm_data.level3shield >= 0 && unit.shield >= algorithm_data.level3shield))
                            {
                                unit.level = 3;
                            }
                            else if ((algorithm_data.level2crew >= 0 && unit.crew >= algorithm_data.level2crew) || (algorithm_data.level2shield >= 0 && unit.shield >= algorithm_data.level2shield))
                            {
                                unit.level = 2;
                            }
                            else
                            {
                                unit.level = 1;
                            }
                        }
                    }
                    else
                    {
                        /*TODO al g rhythm
                         * Need to fix artillery and gunships being 1 per but usually heavy. Usually...

                        Ground algorithm - 2 per company usually = heavy. BUT
                        A-A5 is wild outlier and is light, somehow. idk. May just have to write it off 72 cp 325 cred/pop 400 hp?!?!?!?
                        Rana is light 74 cp 350 cred 200hp
                        Hailfire is light 71 cp 650 cred/pop?!?!?!? 150 hp. But CIS is piloted/droid split and this can actually be assumed as hvy
                        PX-4 is advanced, but falls under >400 hp
                        AT-AA can be under 70 cp 400 hp, 350 per pop
                        Octuptarra is adv idk 122cp 500 cred/pop
	                        Swift is 127 cp, see also hailfire credit... >=500 cred, and 120+ cp?
                        Lancet is adv and 500 cred, 57 cp...
                        AT-OT is adv 94cp, 325 cr
                        1H is hvy 132 cp 555 cr
                         */
                        if (unit.percompany == 1 && unit.companyunits[0].Contains("_Company_Dummy"))
                        {
                            unit.level = 1;
                            /*else //This is pretty much covered by hp where it does count and there are a lot of 
                            {
                                unit.level = 4;
                            }*/
                        }
                        else if (unit.hp > 400)
                        {
                            unit.level = 4;
                        }
                        else if (unit.percompany >= 4)
                        {
                            unit.level = 2;
                        }
                        else
                        {
                            unit.level = 3;
                        }
                    }
               }

                foreach (playablefaction faction in globals.playablefactions)
                {
                    List<string> facstructs = faction.factories;
                    if (space)
                    {
                        facstructs = faction.shipyards;
                    }
                    bool fillstructs = true;
                    foreach (string facstruct in facstructs)
                    {
                        if (unit.UsedStrucutures.Contains(facstruct))
                        {
                            fillstructs = false;
                            if (!unit.FullStrucutures.Contains(facstruct))
                            {
                                unit.FullStrucutures.Add(facstruct);
                            }
                        }
                    }
                    if (fillstructs)
                    {
                        if (space)
                        {
                            if (faction.parallelshipyards)
                            {
                                for (int j = 0; j < facstructs.Count; j++)
                                {
                                    if (!unit.FullStrucutures.Contains(facstructs[j]))
                                    {
                                        unit.FullStrucutures.Add(facstructs[j]);
                                    }
                                }
                            }
                            else
                            {
                                for (int j = unit.level - 1; j < 4; j++)
                                {
                                    if (!unit.FullStrucutures.Contains(facstructs[j]))
                                    {
                                        unit.FullStrucutures.Add(facstructs[j]);
                                    }
                                }
                                if (faction.level42shipyard != "")
                                {
                                    if (!unit.FullStrucutures.Contains(faction.level42shipyard))
                                    {
                                        unit.FullStrucutures.Add(faction.level42shipyard);
                                    }
                                }
                            }
                        }
                        else
                        {
                            int scopedlevel = unit.level;
                            while (scopedlevel > facstructs.Count)
                            {
                                scopedlevel--;
                            }
                            string target = facstructs[scopedlevel-1];
                            for (int j = 0; j < faction.specialfactories.Count; j++)
                            {
                                if (target == faction.specialfactories[j])
                                {
                                    target = faction.specialfactorydefers[j];
                                    break;
                                }
                            }

                            if (!unit.FullStrucutures.Contains(target))
                            {
                                unit.FullStrucutures.Add(target);
                            }
                        }
                    }
                }

                unitset[i] = unit;
                int index = LookupUntemplateID(unit.unitname); //Save in global objects too since that is used in copy/porting operations
                if (index < entities.objecthashes.Count)
                {
                    foreach (int cachedindex in entities.objecthashes[index]) //(unit unidad2 in entities.objects)
                    {
                        unit unidad2 = entities.objects[cachedindex];
                        if (String.Equals(unidad2.unitname, unit.unitname, StringComparison.OrdinalIgnoreCase))
                        {
                            entities.objects[cachedindex] = unit;
                        }
                    }
                }
            }
        }
        private void loadAffilData()
        {
            if (globals.unitsloaded)
            {
                AffilListBox.SelectedItems.Clear();
                return;
            }
            else globals.unitsloaded = true;

            Loading loadscreen = new Loading();
            loadscreen.Show();

            System.Threading.Thread t = new System.Threading.Thread(() => LoadThread(loadscreen));
            t.Start();

            CorpLabel.Text = "";

            /*listfiles = getModFiles("XML\\Units", "*.xml", entities);
            
            parseUnitFolder(listfiles, entities);
            parseGameConstants(GetExtantPath(globals.SourceMod + "XML\\GameConstants.xml"), entities);
            entities.groundCompanies.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
            entities.spaceUnits.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
            entities.groundUnits.Sort((s1, s2) => s1.unitname.CompareTo(s2.unitname));
            untemplate(entities.groundCompanies, entities.groundCompanies,globals.Text);
            untemplate(entities.spaceUnits, entities.spaceUnits, globals.Text);
            untemplate(entities.groundUnits, entities.groundUnits, globals.Text);
            entities.groundCompanies = unitToCompanyData(entities.groundCompanies, entities.groundUnits, entities.containers);*/

            //populateAffilUnits();
        }

        private void LoadThread(Loading loadscreen)
        {
            this.BeginInvoke(new Action(() => this.Enabled = false));
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;

            //if (entities.Text.Count <= 0) //Shouldn't need to avoid reloading unsaved changes from faction tab, do need to avoid not reloading text if submod was changed
            //{
                loadscreen.ChangeText("Reading text file");
                entities.Text = DatParser.ReadDat(getModFile("Text\\MasterTextFile_ENGLISH.dat", entities), ',', 0);
                crcGlobals.initTable();
            //}
            loadscreen.SetQuote(getLoadQuote(entities));

            HeroClassComboBox.BeginInvoke(new Action(() => HeroClassComboBox.Items.Clear()));
            foreach (Text_Entry text in entities.Text)
            {
                if (text.identifier.Contains("TEXT_ENCYCLOPEDIA_CLASS_"))
                {
                    classlabel nu = new classlabel();
                    nu.id = text.identifier;
                    nu.clss = text.entry;
                    HeroClassComboBox.BeginInvoke(new Action(() => HeroClassComboBox.Items.Add(nu)));
                }
            }
            HeroClassComboBox.BeginInvoke(new Action(() => HeroClassComboBox.SelectedIndex = 0));

            loadscreen.BeginInvoke(new Action(() => loadscreen.TopMost = false)); //Make sure it's initially on top, but then let other windows win

            loadscreen.ChangeText("Reading MEG files");
            parseMEGs(entities, UpOneFolder(UpOneFolder(globals.localmodpath)));

            loadscreen.ChangeText("Reading icon file");
            entities.IconData = DatParser.ReadMTD(entities);
            try
            {
                //it seems impossible to open the bmp such that masks are preserved (which also semi resizes for some reason) and such that the file is unlocked
                //This stupid setup is the best workaround I could find
                if(!(entities.MTmaster is null)) entities.MTmaster.Dispose();
                string workaround = globals.LocalMod + "\\Art\\Textures\\MT_Workaround.tga";
                System.IO.Directory.CreateDirectory(globals.LocalMod + "\\Art\\Textures");
                File.Delete(workaround);
                if (globals.greaterdevmode) entities.MTmaster = (Bitmap)Image.FromFile(getModFile("Art\\Textures\\MT_CommandBar.tga", entities));
                else
                {
                    File.Copy(getModFile("Art\\Textures\\MT_CommandBar.tga", entities), workaround);
                    entities.MTmaster = (Bitmap)Image.FromFile(workaround);
                }
                //Bitmap tmp = (Bitmap)Image.FromFile(getModFile("Art\\Textures\\MT_CommandBar.tga", entities));
                //entities.MTmaster = tmp.Clone(new Rectangle(0, 0, tmp.Width, tmp.Height), tmp.PixelFormat);
                //tmp.Dispose();
                /*using (Bitmap bmpTemp = new Bitmap(getModFile("Art\\Textures\\MT_CommandBar.tga", entities)))
                {
                    entities.MTmaster = new Bitmap(bmpTemp);
                }*/
                /*using (Bitmap bmpTemp = (Bitmap)Image.FromFile(getModFile("Art\\Textures\\MT_CommandBar.tga", entities)))
                {
                    entities.MTmaster = new Bitmap(bmpTemp);
                }*/
                globals.MTDtga = false;
            }
            catch
            {
                try
                {
                    entities.MTmaster = (Bitmap)(new TGA(readModBytesOrMeg("Art\\Textures\\MT_CommandBar.tga", entities)));
                    globals.MTDtga = true;
                }
                catch
                {
                    entities.MTmaster = new Bitmap(50, 50);
                }
            };
            entities.readerrors = "";
            //brute force a mask of used icon space
            globals.MTDArray = new bool[entities.MTmaster.Width, entities.MTmaster.Height];
            foreach(IconData icon in entities.IconData)
            {
                for(int x = icon.origin_x; x < icon.origin_x + icon.size_x; x++)
                {
                    for (int y = icon.origin_y; y < icon.origin_y + icon.size_y; y++)
                    {
                        globals.MTDArray[x, y] = true;
                    }
                }
            }

            loadscreen.ChangeText("Reading factions and structures");
            globals.playablefactions = new List<playablefaction>();
            List<string> files = getModFiles("XML\\Structures", "*.xml", entities);
            parseStructuresAndFactions(files);

            loadscreen.ChangeText("Parsing projectile data");
            parseProjectiles(entities);

            loadscreen.ChangeText("Parsing hardpoint data");
            parseHardpoints(entities);

            entities.spaceUnits = new List<unit>();
            entities.groundCompanies = new List<unit>();
            entities.groundUnits = new List<unit>();
            entities.structures = new List<unit>();
            entities.spaceStructures = new List<unit>();
            entities.spaceHeroes = new List<unit>();
            entities.groundCompanies = new List<unit>();
            entities.groundHeroes = new List<unit>();
            entities.fighters = new List<unit>();

            loadscreen.ChangeText("Parsing constants");
            parseCategories(entities);
            parseFlags(entities);
            parseGameConstants(entities);

            loadscreen.ChangeText("Parsing object data");
            parseObjects(entities);
            loadscreen.ChangeText("Resolving object dependencies");
            untemplate(entities);
            loadscreen.ChangeText("Assembing company unit lists");
            unitToCompanyData(entities);
            loadscreen.ChangeText("Categorizing object types");
            categorizeObjects(entities);

            loadscreen.ChangeText("Parsing Prerequisites");
            parsePrereqs(entities.groundCompanies, false);
            parsePrereqs(entities.spaceUnits, true);

            loadscreen.ChangeText("Parsing unit highlights");
            parseHighlights(entities);

            loadscreen.ChangeText("Parsing government mechanics");
            parseGovernment(entities);

            Thread.CurrentThread.CurrentCulture = globals.UIculture;
            loadscreen.CloseLoadScreen();

            UnitCopyFileComboBox.BeginInvoke(new Action(() => UnitCopyFileComboBox.Items.Clear()));
            HeroCopyFileComboBox.BeginInvoke(new Action(() => HeroCopyFileComboBox.Items.Clear()));
            List<string> unitfiles = getModFiles("XML\\Units", "*.xml", entities);
            string defaultfile = "Submod_Units";
            bool defaultfound = false;
            foreach (string unitfile in unitfiles)
            {
                string trimmedfile = LastFolderOrFile(unitfile);
                UnitCopyFileComboBox.BeginInvoke(new Action(() => UnitCopyFileComboBox.Items.Add(trimmedfile)));
                if (trimmedfile == defaultfile + ".xml")
                {
                    defaultfound = true;
                    UnitCopyFileComboBox.BeginInvoke(new Action(() => UnitCopyFileComboBox.SelectedItem = trimmedfile));
                }
            }
            if (!defaultfound)
            {
                NewUnitFileTextBox.Text = defaultfile;
                NewUnitFileCheckBox.Checked = true;
                if(UnitCopyFileComboBox.Items.Count > 0) UnitCopyFileComboBox.BeginInvoke(new Action(() => UnitCopyFileComboBox.SelectedIndex = 0));
            }
            defaultfile = "Submod_Heroes";
            defaultfound = false;
            unitfiles = getModFiles("XML\\Heroes", "*.xml", entities);
            foreach (string unitfile in unitfiles)
            {
                string trimmedfile = LastFolderOrFile(unitfile);
                HeroCopyFileComboBox.BeginInvoke(new Action(() => HeroCopyFileComboBox.Items.Add(trimmedfile)));
                if (trimmedfile == defaultfile + ".xml")
                {
                    defaultfound = true;
                    HeroCopyFileComboBox.BeginInvoke(new Action(() => HeroCopyFileComboBox.SelectedItem = trimmedfile));
                }
            }
            if (!defaultfound)
            {
                NewHeroFileTextBox.Text = defaultfile;
                NewHeroFileCheckBox.Checked = true;
                HeroCopyFileComboBox.BeginInvoke(new Action(() => HeroCopyFileComboBox.SelectedIndex = 0));
            }

            UnitHPCopyFileComboBox.BeginInvoke(new Action(() => UnitHPCopyFileComboBox.Items.Clear()));
            unitfiles = getModFiles("XML\\Hardpoints", "*.xml", entities);
            defaultfile = "Submod_Hardpoints";
            defaultfound = false;
            foreach (string unitfile in unitfiles)
            {
                string trimmedfile = LastFolderOrFile(unitfile);
                UnitHPCopyFileComboBox.Items.Add(trimmedfile);
                if (trimmedfile == defaultfile + ".xml")
                {
                    defaultfound = true;
                    UnitHPCopyFileComboBox.SelectedItem = trimmedfile;
                }
            }
            if (!defaultfound)
            {
                NewUnitHPFileTextBox.Text = defaultfile;
                NewUnitHPFileCheckBox.Checked = true;
                UnitHPCopyFileComboBox.SelectedIndex = 0;
            }

            globals.Transports.Clear();
            globals.AdminTransports.Clear();
            DropshipComboBox.BeginInvoke(new Action(() => DropshipComboBox.Items.Clear()));
            foreach (unit unit in entities.spaceUnits)
            {
                if (IsTransportObject(unit))
                {
                    if (findUnitNameFile(unit, entities).Length == 0)
                    {
                        if (unit.hyperspaceSpeed > 1)
                        {
                            globals.Transports.Add(unit.unitname);
                            DropshipComboBox.BeginInvoke(new Action(() => DropshipComboBox.Items.Add(unit.unitname)));
                        }
                        else globals.AdminTransports.Add(unit.unitname);
                    }
                }
            }
            DropshipComboBox.BeginInvoke(new Action(() => DropshipComboBox.SelectedIndex = 0));

            UnderlayComboBox.BeginInvoke(new Action(() => UnderlayComboBox.Items.Clear()));
            foreach (highlight highlight in entities.highlights)
            {
                if (highlight.name.Contains("Highlight_"))
                {
                    UnderlayComboBox.BeginInvoke(new Action(() => UnderlayComboBox.Items.Add(highlight.name)));
                }
            }

            SpecializationComboBox.BeginInvoke(new Action(() => SpecializationComboBox.Items.Clear()));
            foreach (Specialization spec in entities.Specializations)
            {
                SpecializationComboBox.BeginInvoke(new Action(() => SpecializationComboBox.Items.Add(spec)));
            }

            SpaceRadioButton.BeginInvoke(new Action(() => SpaceRadioButton.Checked = true));
            //populateAffilUnits(true);
            this.BeginInvoke(new Action(() => this.Enabled = true));

            if (globals.autopen) DevModeUnitPass();
        }

        private void populateAffilUnits(bool furst = false)
        {
            AffilListBox.BeginInvoke(new Action(() => AffilListBox.Items.Clear()));
            string[] search = AffilSearchTextBox.Text.Split(';');
            List<unit> units;

            if (SpaceRadioButton.Checked) units = entities.spaceUnits;
            else if (UnitRadioButton.Checked) units = entities.groundUnits;
            else if (SpaceHeroRadioButton.Checked) units = entities.spaceHeroes;
            else if (HeroTeamRadioButton.Checked) units = entities.heroCompanies;
            else if (GroundHeroRadioButton.Checked) units = entities.groundHeroes;
            else units = entities.groundCompanies;

            foreach (unit unit in units)
            {//Todo this can probably be cleaned up. Also you can't see gunships right now
                if(categoryFilter(unit, globals.categories) && !unit.unitname.Contains("Cheat"))
                //if (!unit.unitname.Contains("Template_") && !unit.unitname.Contains("Skirmish") && !unit.unitname.Contains("IA_") && !unit.unitname.Contains("Squadron") && !unit.unitname.Contains("Era_") && (UnitRadioButton.Checked && !unit.unitname.Contains("_Dummy") || (unit.cost > 1 && unit.pop > 0 && unit.fightermode <= 0 && !unit.shield_type.Contains("ShieldS_Gunship"))))
                {
                    bool affil_ok = true;
                    if (!furst) //avoid trying to read cross thread objects on init
                    {
                        if (FactionFilterListBox.SelectedItems.Count > 0)
                        {
                            affil_ok = false;
                            foreach (string filter in FactionFilterListBox.SelectedItems)
                            {
                                if (unit.affiliations.Contains(filter))
                                {
                                    affil_ok = true;
                                    break;
                                }
                            }
                        }
                    }
                    bool match = false;
                    foreach (string term in search)
                    {
                        string lterm = term.ToLower();
                        if (unit.unitname.ToLower().Contains(lterm))
                        {
                            match = true;
                            break;
                        }
                        if (unit.username.ToLower().Contains(lterm))
                        {
                            match = true;
                            break;
                        }
                    }
                    if (affil_ok && (AffilSearchTextBox.Text == "" || match))
                    {
                        AffilListBox.BeginInvoke(new Action(() => AffilListBox.Items.Add(unit.unitname)));
                    }
                }
            }
        }

        private void SetStatVisibility(int mode)
        {
            bool buildable = mode <= 1;
            bool tacticalunit = mode != 1;
            bool groundstuff = mode >= 1;
            bool spaceonly = mode == 0;
            bool companyonly = mode == 1;
            bool groundunitonly = mode == 2;

            PopLabel.Visible = buildable;
            PopBox.Visible = buildable;
            CostLabel.Visible = buildable;
            CostBox.Visible = buildable;
            BuildTimeLabel.Visible = buildable;
            BuildTimeBox.Visible = buildable;
            GUIRowLabel.Visible = buildable;
            GUIRowComboBox.Visible = buildable;

            hpLabel.Visible = tacticalunit;
            hpBox.Visible = tacticalunit;
            hpFinePrintLabel.Visible = tacticalunit;
            ATypeLabel.Visible = tacticalunit;
            ATypeComboBox.Visible = tacticalunit;
            ShieldLabel.Visible = tacticalunit;
            ShieldBox.Visible = tacticalunit;
            STypeLabel.Visible = tacticalunit;
            STypeComboBox.Visible = tacticalunit;
            RegenLabel.Visible = tacticalunit;
            RegenBox.Visible = tacticalunit;
            SpeedLabel.Visible = tacticalunit;
            SpeedBox.Visible = tacticalunit;
            AccelLabel.Visible = spaceonly;
            AccelBox.Visible = spaceonly;
            TurnLabel.Visible = tacticalunit;
            TurnBox.Visible = tacticalunit;

            ConcurrentLabel.Visible = spaceonly;//buildable; TODO Ground companies need different Lua based handling eventually
            ConcurrentBox.Visible = spaceonly;//buildable;
            LifetimeLabel.Visible = spaceonly;
            LifetimeBox.Visible = spaceonly;
        }

        private void SetHeroCopy(bool groundmode, bool respectprev = true)
        {
            if(!respectprev || BaseHeroTextBox.Text == "")
            {
                if (groundmode != globals.NewHeroGroundMode)
                {
                    BaseHeroTextBox.Text = "";

                    FlagshipTextBox.Visible = !groundmode;
                    FlagshipLabel.Visible = !groundmode;
                    DropshipComboBox.Visible = groundmode;
                    DropshipLabel.Visible = groundmode;
                    NewDropshipCheckBox.Visible = groundmode;
                    NewHeroAffilListBox.Visible = groundmode;
                    UnderlayComboBox.Visible = groundmode;
                    UnderlayLabel.Visible = groundmode;
                    ChangeHighlightButton.Visible = groundmode;
                    ClearUnderlayButton.Visible = groundmode;

                    if (groundmode) FighterSourceLabel.Text = "Escort Source Override:";
                    else FighterSourceLabel.Text = "Fighter Source Override:";
                    StandardFighterModeCheckBox.Visible = !groundmode;
                }
                globals.NewHeroGroundMode = groundmode;
            }
        }

        private void SpaceRadioButton_CheckedChanged(object sender, EventArgs e)
        {
            populateAffilUnits();
            foreach (ListBox control in UnitAffilPanel.Controls.OfType<ListBox>())
            {
                control.Items.Clear();
                playablefaction faction = globals.playablefactions[0]; //placeholder so the compiler doesn't complain. The next loop will match
                foreach (playablefaction fac in globals.playablefactions)
                {
                    if (fac.factionname == control.Tag.ToString())
                    {
                        faction = fac;
                        break;
                    }
                }
                foreach (string shipyard in faction.shipyards)
                {
                    control.Items.Add(shipyard);
                }
            }
            ATypeComboBox.Items.Clear();
            foreach (string type in entities.SpaceArmors) ATypeComboBox.Items.Add(type);
            STypeComboBox.Items.Clear();
            foreach (string type in entities.SpaceShields) STypeComboBox.Items.Add(type);
            FilterComboBox.Visible = true;
            FilterLabel.Visible = true;
            SetStatVisibility(0);
            SetHeroCopy(false);
        }

        private void GroundRadioButton_CheckedChanged(object sender, EventArgs e)
        {
            populateAffilUnits();
            foreach (ListBox control in UnitAffilPanel.Controls.OfType<ListBox>())
            {
                control.Items.Clear();
                playablefaction faction = globals.playablefactions[0]; //placeholder so the compiler doesn't complain. The next loop will match
                foreach (playablefaction fac in globals.playablefactions)
                {
                    if (fac.factionname == control.Tag.ToString())
                    {
                        faction = fac;
                        break;
                    }
                }
                foreach (string factory in faction.factories)
                {
                    control.Items.Add(factory);
                }
            }
            FilterComboBox.Visible = false;
            FilterLabel.Visible = false;

            SetStatVisibility(1);
        }

        private void UnitRadioButton_CheckedChanged(object sender, EventArgs e)
        {
            populateAffilUnits();
            ATypeComboBox.Items.Clear();
            foreach (string type in entities.GroundArmors) ATypeComboBox.Items.Add(type);
            STypeComboBox.Items.Clear();
            foreach (string type in entities.GroundShields) STypeComboBox.Items.Add(type);

            SetStatVisibility(2);
            SetHeroCopy(true);
        }

        private void GroundHeroRadioButton_CheckedChanged(object sender, EventArgs e)
        {
            populateAffilUnits();
            ATypeComboBox.Items.Clear();
            foreach (string type in entities.GroundArmors) ATypeComboBox.Items.Add(type);
            STypeComboBox.Items.Clear();
            foreach (string type in entities.GroundShields) STypeComboBox.Items.Add(type);

            SetStatVisibility(2);
            SetHeroCopy(true);
        }

        private void HeroTeamRadioButton_CheckedChanged(object sender, EventArgs e)
        {
            populateAffilUnits();
            FilterComboBox.Visible = false;
            FilterLabel.Visible = false;

            SetStatVisibility(1);
        }

        private void SpaceHeroRadioButton_CheckedChanged(object sender, EventArgs e)
        {
            populateAffilUnits();
            ATypeComboBox.Items.Clear();
            foreach (string type in entities.SpaceArmors) ATypeComboBox.Items.Add(type);
            STypeComboBox.Items.Clear();
            foreach (string type in entities.SpaceShields) STypeComboBox.Items.Add(type);
            FilterComboBox.Visible = true;
            FilterLabel.Visible = true;
            SetStatVisibility(0);
            SetHeroCopy(false);
        }

        private void AffilSearchTextBox_TextChanged(object sender, EventArgs e)
        {
            populateAffilUnits();
        }

        private void FactionFilterListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            populateAffilUnits();
        }

        private void SkirmishListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            globals.categories.Clear();
            foreach (int id in SkirmishListBox.SelectedIndices) globals.categories.Add(id);
            populateAffilUnits();
        }

        private void FactionFilterClearButton_Click(object sender, EventArgs e)
        {
            FactionFilterListBox.SelectedItems.Clear();
        }

        private void InfluenceCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (InfluenceCheckBox.Checked)
            {
                foreach (CheckBox control in UnitAffilPanel.Controls.OfType<CheckBox>()) control.Checked = true;
                if (GroundRadioButton.Checked)
                {
                    foreach (ListBox control in UnitAffilPanel.Controls.OfType<ListBox>()) control.SelectedItems.Clear();
                }
            }
        }

        private void AffilListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            bool Multi = false;
            if (AffilListBox.SelectedItems.Count > 1)
            {
                Multi = true;
            }
            else if (AffilListBox.SelectedItems.Count == 1)
            {
                List<unit> units = entities.spaceUnits;
                if (GroundRadioButton.Checked)
                {
                    units = entities.groundCompanies;
                }
                else if (UnitRadioButton.Checked)
                {
                    units = entities.groundUnits;
                }
                else if (SpaceHeroRadioButton.Checked)
                {
                    units = entities.spaceHeroes;
                }
                else if (HeroTeamRadioButton.Checked)
                {
                    units = entities.heroCompanies;
                }
                else if (GroundHeroRadioButton.Checked)
                {
                    units = entities.groundHeroes;
                }
                foreach (unit unit in units)
                {
                    if (unit.unitname == AffilListBox.SelectedItem.ToString())
                    {
                        AffilListBox.Tag = unit;
                        UnitLocksLabel.Text = "";
                        if (!Multi)
                        {
                            if(unit.techlevel > 5) UnitLocksLabel.Text = "Locked by Tech Level";
                            else if(unit.locked > 0) UnitLocksLabel.Text = "Initially locked";
                            else UnitLocksLabel.Text = "Unlocked by default";
                            //UnitLocksLabel.Text += "\nFor more specific details, select a faction name below";
                            //todo move checkUnitAvailibility to shared functions and and add the handler
                        }
                        if (!UnitRadioButton.Checked)
                        {
                            if (SpaceRadioButton.Checked) CorpLabel.Text = "Filter: ";
                            else CorpLabel.Text = "Corporations: ";
                            CorpLabel.Text += unit.corporations;
                            PlanetTextBox.Text = SerializeStringArray(unit.planets);
                            if (unit.office != "") CorpLabel.Text += " " + unit.office;
                            foreach (CheckBox control in UnitAffilPanel.Controls.OfType<CheckBox>())
                            {
                                control.Checked = false;
                                foreach (string affil in unit.affiliations)
                                {
                                    if (control.Tag.ToString() == affil)
                                    {
                                        control.Checked = true;
                                    }
                                }
                            }
                            FilterComboBox.SelectedIndex = unit.level - 1;
                            foreach (ListBox control in UnitAffilPanel.Controls.OfType<ListBox>())
                            {
                                control.SelectedIndex = -1;
                                List<string> notself = new List<string>();
                                foreach (string item in control.Items)
                                {
                                    if (!(unit.UsedStrucutures is null) && unit.UsedStrucutures.Contains(item))
                                    {
                                        notself.Add(item);
                                    }
                                    if (!(unit.FullStrucutures is null) && unit.FullStrucutures.Contains(item))
                                    {
                                        notself.Add(item);
                                    }
                                }
                                foreach (string item in notself)
                                {
                                    control.SelectedItems.Add(item);
                                }
                            }
                            if (unit.influence > 0)
                            {
                                InfluenceNumericUpDown.Value = unit.influence;
                                InfluenceCheckBox.Checked = true;
                            }
                            else
                            {
                                InfluenceNumericUpDown.Value = 1;
                                InfluenceCheckBox.Checked = false;
                            }
                        }
                        if (PopBox.Visible)
                        {
                            try
                            {
                                PopBox.Value = unit.pop;
                            }
                            catch
                            {
                                PopBox.Value = 1;
                            }
                        }
                        if (CostBox.Visible)
                        {
                            try
                            {
                                CostBox.Value = unit.cost;
                            }
                            catch
                            {
                                CostBox.Value = 0;
                            }
                        }
                        if (BuildTimeBox.Visible)
                        {
                            try
                            {
                                BuildTimeBox.Value = unit.buildtime;
                            }
                            catch
                            {
                                BuildTimeBox.Value = 0;
                            }
                        }
                        if (CrewBox.Visible)
                        {
                            try
                            {
                                CrewBox.Value = unit.crew;
                            }
                            catch
                            {
                                CrewBox.Value = 0;
                            }
                        }
                        if (CPBox.Visible)
                        {
                            CPBox.Value = (decimal)unit.cp;
                            bool space = false;
                            if(SpaceRadioButton.Checked || SpaceHeroRadioButton.Checked)
                            {
                                (float range, float acctier) = hardpointExamine(unit);
                                double calccp = CalculateSpaceCPfromUnit(unit, acctier, entities);
                                try
                                {
                                    CPCalcBox.Value = (decimal)calccp;
                                    calccp += getComplementCP(unit, entities, true);
                                    PopCalcBox.Value = (decimal)(CalculateSpacePop(calccp, 20000)); //todo read length
                                    CostCalcBox.Value = (decimal)(CalculateSpaceCost(calccp));
                                    BuildTimeCalcBox.Value = (decimal)(CalculateSpaceBuildTime(calccp, 1)); //todo allow configureable crew efficiency?
                                }
                                catch
                                {
                                    CPCalcBox.Value = 0;
                                    PopCalcBox.Value = 0;
                                    CostCalcBox.Value = 0;
                                    BuildTimeCalcBox.Value = 0;
                                    MaintenanceCalcBox.Value = 0;
                                    BountyCalcBox.Value = 0;
                                }
                                try
                                {
                                    RangeAdjustBox.Value = (decimal)range;
                                }
                                catch
                                {
                                    RangeAdjustBox.Value = 0;
                                }
                                try
                                {
                                    AccTierBox.Value = (decimal)acctier;
                                }
                                catch
                                {
                                    AccTierBox.Value = 0;
                                }
                                space = true;
                            }
                            if (UnitRadioButton.Checked || GroundHeroRadioButton.Checked)
                            {
                                double calccp = CalculateGroundCPfromUnit(unit, entities);
                                try
                                {
                                    CPCalcBox.Value = (decimal)calccp;
                                }
                                catch
                                {
                                    CPCalcBox.Value = 0;
                                }
                                PopCalcBox.Value = PopBox.Value;
                            }
                            PopCalcLabel.Visible = space;
                            PopCalcBox.Visible = space;
                            HPExamineFinePrintLabel.Visible = space;
                            RangeAdjustBox.Visible = space;
                            RangeAdjustLabel.Visible = space;
                            AccTierBox.Visible = space;
                            AccTierLabel.Visible = space;
                            CostCalcLabel.Visible = space;
                            CostCalcBox.Visible = space;
                            MaintenanceCalcBox.Visible = space;
                            BountyCalcBox.Visible = space;
                            BuildTimeCalcLabel.Visible = space;
                            BuildTimeCalcBox.Visible = space;
                        }
                        if (MaintenanceBox.Visible)
                        {
                            try
                            {
                                MaintenanceBox.Value = (decimal)unit.maintenance;
                            }
                            catch
                            {
                                MaintenanceBox.Value = 0;
                            }
                        }
                        if (BountyBox.Visible)
                        {
                            try
                            {
                                BountyBox.Value = unit.bounty;
                            }
                            catch
                            {
                                BountyBox.Value = 0;
                            }
                        }
                        if (GUIRowComboBox.Visible)
                        {
                            if (unit.gui_row == 0) GUIRowComboBox.SelectedIndex = 1;
                            if (unit.gui_row == 1) GUIRowComboBox.SelectedIndex = 0;
                        }

                        if (unit.hp > 0)
                        {
                            if (hpBox.Visible) hpBox.Value = unit.hp;
                            if (unit.targetablehps) hpBox.Enabled = false;
                            else hpBox.Enabled = true;
                        }
                        else
                        {
                            hpBox.Value = 0;
                            hpBox.Enabled = false;
                        }
                        if (unit.armor_type != null && ATypeComboBox.Items.Contains(unit.armor_type))
                        {
                            if (ATypeComboBox.Visible) ATypeComboBox.SelectedIndex = ATypeComboBox.FindStringExact(unit.armor_type);
                            ATypeComboBox.Enabled = true;
                        }
                        else
                        {
                            ATypeComboBox.SelectedIndex = -1;
                            ATypeComboBox.Enabled = false;
                        }
                        if (unit.shield_type != null && STypeComboBox.Items.Contains(unit.shield_type))
                        {
                            if (STypeComboBox.Visible) STypeComboBox.SelectedIndex = STypeComboBox.FindStringExact(unit.shield_type);
                            STypeComboBox.Enabled = true;
                        }
                        else
                        {
                            STypeComboBox.SelectedIndex = -1;
                            STypeComboBox.Enabled = false;
                        }
                        if (unit.shield > 0)
                        {
                            if (ShieldBox.Visible) ShieldBox.Value = unit.shield;
                            ShieldBox.Enabled = true;
                        }
                        else
                        {
                            ShieldBox.Value = 0;
                            ShieldBox.Enabled = false;
                        }
                        if (unit.regen > 0)
                        {
                            if (RegenBox.Visible) RegenBox.Value = (Decimal)unit.regen;
                            RegenBox.Enabled = true;
                        }
                        else
                        {
                            RegenBox.Value = 0;
                            RegenBox.Enabled = false;
                        }
                        if (unit.speed > 0)
                        {
                            if (SpeedBox.Visible) SpeedBox.Value = (Decimal)unit.speed;
                            SpeedBox.Enabled = true;
                        }
                        else
                        {
                            SpeedBox.Value = 0;
                            SpeedBox.Enabled = false;
                        }
                        if (unit.min_speed > 0)
                        {
                            if (MinSpeedBox.Visible) MinSpeedBox.Value = (Decimal)unit.min_speed;
                            MinSpeedBox.Enabled = true;
                        }
                        else
                        {
                            MinSpeedBox.Value = 0;
                            MinSpeedBox.Enabled = false;
                        }
                        if (unit.turn > 0)
                        {
                            if (TurnBox.Visible) TurnBox.Value = (Decimal)unit.turn;
                            TurnBox.Enabled = true;
                        }
                        else
                        {
                            TurnBox.Value = 0;
                            TurnBox.Enabled = false;
                        }
                        TurnBox.Enabled = unit.elementName != "GroundInfantry";
                        if (unit.accel > 0)
                        {
                            if (AccelBox.Visible) AccelBox.Value = (Decimal)unit.accel;
                            AccelBox.Enabled = true;
                        }
                        else
                        {
                            AccelBox.Value = 0;
                            AccelBox.Enabled = false;
                        }
                        if (unit.limit_concurrent > 0)
                        {
                            if (ConcurrentBox.Visible) ConcurrentBox.Value = (Decimal)unit.limit_concurrent;
                            ConcurrentBox.Enabled = true;
                        }
                        else
                        {
                            ConcurrentBox.Value = 0;
                            ConcurrentBox.Enabled = false;
                        }
                        if (unit.limit_lifetime > 0)
                        {
                            if (LifetimeBox.Visible) LifetimeBox.Value = (Decimal)unit.limit_lifetime;
                            LifetimeBox.Enabled = true;
                        }
                        else
                        {
                            LifetimeBox.Value = 0;
                            LifetimeBox.Enabled = false;
                        }
                        if (unit.variantchain.Count > 0)
                        {
                            VariantChainLabel.Text = "Variant Chain: " + unit.variantchain[unit.variantchain.Count - 1];
                            for (int i = unit.variantchain.Count - 2; i >= 0; i--) VariantChainLabel.Text += ", " + unit.variantchain[i];
                        }
                        else VariantChainLabel.Text = "";
                        VariantLabel.Text = FindDescendants(unit.unitname, units);
                        updateStatsIcon(unit.icon);

                        string newname = FindNewUnitID(unit.unitname, entities);
                        //todo create funtion to check if any unit in any unit list exists, also call on saving
                        CopyUnitNameTextBox.Text = newname;
                        CopyUnitUsernameTextBox.Text = unit.username;
                        string[] tooltip = SplitXMLWhitespaceList(unit.tooltip);
                        if (tooltip.Length > 0) CopyUnitDescTextBox.Text = Find_Text_Entry(tooltip[0],entities);
                        else CopyUnitDescTextBox.Text = "";
                    }
                }
            }

            foreach (ListBox control in UnitAffilPanel.Controls.OfType<ListBox>())
            {
                control.Visible = !Multi;
                ReqStructLabel.Visible = !Multi;
                ReqStructWarning.Visible = Multi;
                CorpLabel.Visible = !Multi;
                InfluenceCheckBox.Visible = !Multi;
                InfluenceLabel.Visible = !Multi;
                InfluenceNumericUpDown.Visible = !Multi;
                PlanetTextBox.Visible = !Multi;
                PlanetLabel.Visible = !Multi;
                if (SpaceRadioButton.Checked) {
                    FilterComboBox.Visible = !Multi;
                    FilterLabel.Visible = !Multi;
                }
            }
        }

        private void updateStatsIcon(string icon)
        {
            IconPictureBox.Image = new Bitmap(IconPictureBox.Width, IconPictureBox.Height);
            IconData icondata = DatParser.GetIconData(icon, entities);
            if (icondata.size_x > 0 && entities.MTmaster != null)
            {
                // Create a Graphics object to do the drawing, *with the new bitmap as the target*
                using (Graphics g = Graphics.FromImage(IconPictureBox.Image))
                {
                    g.DrawImage(entities.MTmaster, 0, 0, new Rectangle(icondata.origin_x, icondata.origin_y, icondata.size_x, icondata.size_y), GraphicsUnit.Pixel);
                }
            }
            IconPictureBox.Tag = icon;
        }

        private void updateHeroIcon(string icon)
        {
            HeroIconPictureBox.Image = new Bitmap(HeroIconPictureBox.Width, HeroIconPictureBox.Height);
            IconData icondata = DatParser.GetIconData(icon, entities);
            if (icondata.size_x > 0 && entities.MTmaster != null)
            {
                // Create a Graphics object to do the drawing, *with the new bitmap as the target*
                using (Graphics g = Graphics.FromImage(HeroIconPictureBox.Image))
                {
                    g.DrawImage(entities.MTmaster, 0, 0, new Rectangle(icondata.origin_x, icondata.origin_y, icondata.size_x, icondata.size_y), GraphicsUnit.Pixel);
                }
            }
            HeroIconPictureBox.Tag = icon;
        }

        private void AffilAllButton_Click(object sender, EventArgs e)
        {
            foreach (CheckBox control in UnitAffilPanel.Controls.OfType<CheckBox>()) control.Checked = true;
        }

        private void AffilNoneButton_Click(object sender, EventArgs e)
        {
            foreach (CheckBox control in UnitAffilPanel.Controls.OfType<CheckBox>()) control.Checked = false;
        }

        private void AffilClearButton_Click(object sender, EventArgs e)
        {
            AffilListBox.SelectedItems.Clear();
        }

        private void WriteXMLTag(string tagname, string value, XmlDocument doc, XmlNode XMLunit, int indent = 2, bool newline = true, bool append = false)
        {
            XmlNode tag = XMLunit.SelectSingleNode("descendant::" + tagname);
            if (append == false && tag != null) tag.InnerText = value;
            else
            {
                string w = "";
                for (int i = 0; i < indent; i++) w += "\t";
                XmlNode ws = doc.CreateTextNode(w);
                XMLunit.AppendChild(ws);
                XmlNode elem = doc.CreateElement(tagname);
                elem.InnerText = value;
                XMLunit.AppendChild(elem);
                w = "\n";
                if (newline) w += "\n";
                XmlNode linebreak = doc.CreateTextNode(w);
                XMLunit.AppendChild(linebreak);
            }
        }

        private void WriteTierBonus(XmlDocument doc, XmlNode node, bool ground, int tier, CommandTrait trait1, CommandTrait trait2)
        {
            float tierbase = 0.03f * tier;
            float damage = tierbase + trait1.attack + trait2.attack;
            float defense = tierbase + trait1.defense + trait2.defense;
            float speed = tierbase + trait1.speed + trait2.speed;
            float fow = tierbase + trait1.fow + trait2.fow;
            WriteBonusAbility(doc, node, ground, "Command_Tier_" + tier.ToString("00"), "All", "", damage, defense, speed, fow, 0);
        }

        private void WriteSpecialization(XmlDocument doc, XmlNode node, bool ground, Specialization spec)
        {
            float specbase = 0.06f;
            if (entities.version <= 35 && entities.modid != "icw") specbase = 0.03f;

            WriteBonusAbility(doc, node, ground, spec.name + "_Specialist", spec.categories, spec.units, specbase, specbase, specbase, specbase, 1);
        }

        private void WriteBonusAbility(XmlDocument doc, XmlNode node, bool ground, string name, string category, string units, float damage, float defense, float speed, float fow, int stacking)
        {
            string indent = "\t\t\t";
            node.AppendChild(doc.CreateTextNode(indent));
            XmlNode able = doc.CreateElement("Combat_Bonus_Ability");
            XmlAttribute attribute = doc.CreateAttribute("Name");
            attribute.Value = name + "_Combat_Bonus";

            able.Attributes.Append(attribute);
            string ws = "\n\t\t\t\t";
            
            able.AppendChild(doc.CreateTextNode(ws));
            XmlNode act = doc.CreateElement("Activation_Style");
            if (ground) act.InnerText = " Ground_Automatic ";
            else act.InnerText = " Space_Automatic ";
            able.AppendChild(act);

            able.AppendChild(doc.CreateTextNode(ws));
            XmlNode cats = doc.CreateElement("Applicable_Unit_Categories");
            cats.InnerText = category;
            able.AppendChild(cats);

            able.AppendChild(doc.CreateTextNode(ws));
            XmlNode types = doc.CreateElement("Applicable_Unit_Types");
            types.InnerText = units;
            able.AppendChild(types);
            able.AppendChild(doc.CreateTextNode(ws));
            XmlNode xcl = doc.CreateElement("Excluded_Unit_Types");
            xcl.InnerText = " Ground_Ion_Cannon, Ground_Hypervelocity_Gun ";
            able.AppendChild(xcl);

            string formatstring = "0.00";
            able.AppendChild(doc.CreateTextNode(ws));
            XmlNode dmg = doc.CreateElement("Damage_Bonus_Percentage");
            dmg.InnerText = damage.ToString(formatstring);
            able.AppendChild(dmg);
            able.AppendChild(doc.CreateTextNode(ws));
            XmlNode def = doc.CreateElement("Defense_Bonus_Percentage");
            def.InnerText = defense.ToString(formatstring);
            able.AppendChild(def);
            able.AppendChild(doc.CreateTextNode(ws));
            XmlNode spd = doc.CreateElement("Movement_Speed_Bonus_Percentage");
            spd.InnerText = speed.ToString(formatstring);
            able.AppendChild(spd);

            able.AppendChild(doc.CreateTextNode(ws));
            XmlNode stk = doc.CreateElement("Stacking_Category");
            stk.InnerText = stacking.ToString();
            able.AppendChild(stk);

            string nl = "\n";
            able.AppendChild(doc.CreateTextNode(nl));
            able.AppendChild(doc.CreateTextNode(indent));
            node.AppendChild(able);
            node.AppendChild(doc.CreateTextNode(nl));


            node.AppendChild(doc.CreateTextNode(indent));
            XmlNode able2 = doc.CreateElement("Battlefield_Modifier_Ability");
            XmlAttribute attribute2 = doc.CreateAttribute("Name");
            attribute2.Value = name + "_FOW_Increase";
            able2.Attributes.Append(attribute2);

            able2.AppendChild(doc.CreateTextNode(ws));
            XmlNode init = doc.CreateElement("Initially_Enabled");
            init.InnerText = "Yes";
            able2.AppendChild(init);
            able2.AppendChild(doc.CreateTextNode(ws));
            XmlNode act2 = doc.CreateElement("Activation_Style");
            act2.InnerText = act.InnerText;
            able2.AppendChild(act2);
            if (category != "")
            {
                XmlNode cats2 = doc.CreateElement("Applicable_Unit_Categories");
                cats2.InnerText = category;
                able2.AppendChild(cats2);
            }
            if (units != "")
            {
                XmlNode types2 = doc.CreateElement("Applicable_Unit_Types");
                types2.InnerText = units;
                able2.AppendChild(types2);
            }

            able2.AppendChild(doc.CreateTextNode(ws));
            XmlNode fw = doc.CreateElement("FOW_Reveal_Range_Multiplier");
            fw.InnerText = (1 + fow).ToString(formatstring); //silly inconsistent additive and multiplicative math
            able2.AppendChild(fw);
            able2.AppendChild(doc.CreateTextNode(ws));
            XmlNode ally = doc.CreateElement("Apply_To_All_Allies");
            ally.InnerText = "Yes";
            able2.AppendChild(ally);
            able2.AppendChild(doc.CreateTextNode(ws));
            XmlNode stk2 = doc.CreateElement("Stacking_Category");
            stk2.InnerText = stacking.ToString();
            able2.AppendChild(stk2);
            able2.AppendChild(doc.CreateTextNode(nl));
            able2.AppendChild(doc.CreateTextNode(indent));
            node.AppendChild(able2);
            node.AppendChild(doc.CreateTextNode(nl));
        }

        private string FindNewUnitID(string ID, entities entities)
        {
            string corenne = ID;
            while (entities.objects.FindIndex(x => x.unitname == corenne) >= 0)
            {
                corenne += "_Copy";
            }
            return corenne;
        }

        private string FindNewStringID(string ID, entities entities)
        {
            string corenne = ID;
            while(entities.Text.FindIndex(x => x.identifier == corenne) >= 0)
            {
                corenne += "_COPY";
            }
            return corenne;
        }

        private string FindNewHardpointName(string HP, entities entities)
        {
            string corenne = HP;
            while (entities.hardpoints.FindIndex(x => x.name == corenne) >= 0)
            {
                corenne += "_Copy";
            }
            return corenne;
        }

        private List<string> GetCopyUnits(string name, entities entities, bool portingmode = false, bool portTransport = false, bool fightermode = false)
        {//Recursively get all related units to copy for a deep copy, with extra fields for a port 
            List<string> corenne = new List<string>();
            unit unit = entities.objects.FirstOrDefault(x => string.Equals(x.unitname, name, StringComparison.OrdinalIgnoreCase));
            if (!(unit.unitname is null) && unit.unitname != "")
            {
                corenne.Add(unit.unitname);
                if (unit.unitname.Contains("_Dummy"))
                {
                    List<string> spawns = getGroundUnitLibrary(unit.unitname, entities);
                    foreach (string spawn in spawns)
                    {
                        List<string> hailene = GetCopyUnits(spawn, entities, portingmode); //shpuldn't need to recursively check transports, only on main company
                        foreach (string subunit in hailene)
                        {
                            if (!corenne.Contains(subunit)) corenne.Add(subunit);
                        }
                    }
                }
                if (unit.unitname.Contains("_Group"))
                {
                    List<string> spawns = getSpaceUnitLibrary(unit.unitname, entities);
                    foreach(string spawn in spawns)
                    {
                        List<string> hailene = GetCopyUnits(spawn, entities, portingmode);
                        foreach (string subunit in hailene)
                        {
                            if (!corenne.Contains(subunit)) corenne.Add(subunit);
                        }
                    }
                }
                if (unit.container != "")
                {
                    List<string> hailene = GetCopyUnits(unit.container, entities, portingmode);
                    foreach (string subunit in hailene)
                    {
                        if (!corenne.Contains(subunit)) corenne.Add(subunit);
                    }
                }
                if (portingmode)
                {
                    if (unit.variantbase != "")
                    {
                        List<string> hailene = GetCopyUnits(unit.variantbase, entities, portingmode);
                        foreach (string subunit in hailene)
                        {
                            if (!corenne.Contains(subunit)) corenne.Add(subunit);
                        }
                    }
                    if (unit.bombingRunUnit != "")
                    {
                        List<string> hailene = GetCopyUnits(unit.bombingRunUnit, entities, portingmode);
                        foreach (string subunit in hailene)
                        {
                            if (!corenne.Contains(subunit)) corenne.Add(subunit);
                        }
                    }
                }
                if (portTransport && unit.transport != "")
                {
                    List<string> hailene = GetCopyUnits(unit.transport, entities, portingmode);
                    foreach (string subunit in hailene)
                    {
                        if (!corenne.Contains(subunit)) corenne.Add(subunit);
                    }
                }
                if (unit.companyunits.Count > 0)
                {
                    List<string> chequed = new List<string>();
                    foreach (string comp in unit.companyunits)
                    {
                        if (!chequed.Contains(comp))
                        {
                            chequed.Add(comp);
                            List<string> hailene = GetCopyUnits(comp, entities, portingmode);
                            foreach (string subunit in hailene)
                            {
                                if (!corenne.Contains(subunit)) corenne.Add(subunit);
                            }
                        }
                    }
                }
                if (fightermode)
                {
                    List<unit> squadrons = entities.objects.FindAll(x => x.companyunits.Contains(name));
                    List<string> chequed = new List<string>();
                    foreach (unit squadron in squadrons)
                    {
                        if (!chequed.Contains(squadron.unitname))
                        {
                            chequed.Add(squadron.unitname);
                            List<string> hailene = GetCopyUnits(squadron.unitname, entities, portingmode);
                            foreach (string subunit in hailene)
                            {
                                if (!corenne.Contains(subunit)) corenne.Add(subunit);
                            }
                        }
                    }
                }
            }
            return corenne;
        }

        private void SaveUnitButton_Click(object sender, EventArgs e)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            List<unit> unitlist = entities.spaceUnits;
            if (GroundRadioButton.Checked) unitlist = entities.groundCompanies;
            else if (UnitRadioButton.Checked) unitlist = entities.groundUnits;
            else if (SpaceHeroRadioButton.Checked) unitlist = entities.spaceHeroes;
            else if (HeroTeamRadioButton.Checked) unitlist = entities.heroCompanies;
            else if (GroundHeroRadioButton.Checked) unitlist = entities.groundHeroes;
            if (UnitTabControl.SelectedIndex == 0) //Affiliations
            {
                string affils = "";
                List<string> affilist = new List<string>();
                bool first = true;

                string[] CustomLib = File.ReadAllLines(getModFile("Scripts\\Library\\CustomLibrary.lua", entities));
                List<int> CustomStartIndexes = new List<int>();
                List<int> CustomEndIndexes = new List<int>();

                foreach (CheckBox control in UnitAffilPanel.Controls.OfType<CheckBox>())
                {
                    if (control.Checked)
                    {
                        if (!first)
                        {
                            affils += ", ";
                        }
                        string faction = (String)control.Tag;
                        affils += faction;
                        affilist.Add(faction);
                        first = false;
                    }
                }
                foreach (playablefaction fac in globals.playablefactions)
                {
                    string faction = fac.factionname;
                    int foundfaction = 0;
                    string faction2 = "[\"" + faction + "\"]";
                    string faction3 = faction.ToUpper(); //Capitalization changed between FotR 1.5 and TR 3.5
                    for (int index = 0; index < CustomLib.Length; index++)
                    {
                        if (CustomLib[index].Contains(faction2) || CustomLib[index].Contains(faction3)) foundfaction = 1;
                        if (foundfaction == 1 && CustomLib[index].Contains("RosterUnits"))
                        {
                            foundfaction = 2;
                            CustomStartIndexes.Add(index); //new objects will be added to the top line
                        }
                        if (foundfaction == 2 && CustomLib[index].Contains("}"))
                        {
                            CustomEndIndexes.Add(index);
                            break;
                        }
                    }
                }

                XmlDocument factiondoc = new XmlDocument();
                factiondoc.PreserveWhitespace = true;
                factiondoc.Load(getModFile("XML\\Factions.xml", entities));
                XmlNode facroot = factiondoc.DocumentElement;
                var docfactions = facroot.SelectNodes("descendant::Faction");
                List<string> TemplateList = new List<string>(); //Save names of units used as templates so latter modifications in the loop will not overwrite
                foreach (string unitname in AffilListBox.SelectedItems)
                {
                    string structurefield = "";
                    List<string> structurelist = new List<string>();
                    bool firststruct = true;
                    string structureSuffix = "";
                    string templateUnit = "";
                    string templatePath = "";

                    for (int i = 0; i < unitlist.Count; i++)
                    {
                        if (unitlist[i].unitname == unitname)
                        {
                            unit unit = unitlist[i];
                            foreach (XmlElement faction in docfactions)
                            {
                                string facname = faction.GetAttribute("Name");
                                if (SpaceRadioButton.Checked && affilist.Contains(facname) && unit.tooltip.Contains("TEXT_TOOLTIP_CAPABILITY_ORBITAL_BOMBARDMENT"))
                                {
                                    XmlNode node = faction.SelectSingleNode("descendant::Bombardment_Required_Orbital_Ships");
                                    string bombard = node.InnerText.Trim();
                                    string[] bombards = ReadXMLCSString(bombard);
                                    if (!bombards.Contains(unitname))
                                    {
                                        bombard = unitname + ",\r\n\t\t\t" + bombard;
                                        node.InnerText = bombard;
                                    }
                                }
                            }
                            for (int index = 0; index < globals.playablefactions.Count; index++)
                            {
                                if(index < CustomStartIndexes.Count)
                                {
                                    string facname = (string)globals.playablefactions[index].factionname;
                                    if (affilist.Contains(facname))
                                    {
                                        bool add = true;
                                        if (!unit.affiliations.Contains(facname)) add = true;
                                        else
                                        {
                                            for (int j = CustomStartIndexes[index]; j < CustomEndIndexes[index]; j++)
                                            {
                                                if (CustomLib[j].Contains("\"" + unitname + "\""))
                                                {
                                                    add = false;
                                                    break;
                                                }
                                            }
                                        }
                                        if (add) CustomLib[CustomStartIndexes[index]] += "\"" + unitname + "\", ";
                                    }
                                    if (!affilist.Contains(facname) && unit.affiliations.Contains(facname))
                                    {
                                        //Remove existing
                                        string tokill = "\"" + unitname + "\"";
                                        for (int j = CustomStartIndexes[index]; j < CustomEndIndexes[index]; j++)
                                        {
                                            CustomLib[j] = CustomLib[j].Replace(tokill + ",", "");
                                            CustomLib[j] = CustomLib[j].Replace(tokill, "");
                                        }
                                    }
                                }
                            }

                            if (TemplateList.Contains(unitname))
                            {
                                foreach (string reqstru in unit.UsedStrucutures)
                                {
                                    structurelist.Add(reqstru);
                                    if (firststruct) firststruct = false;
                                    else structurefield += " | ";
                                    structurefield += reqstru;
                                }
                            }
                            if (AffilListBox.SelectedItems.Count > 1)
                            {
                                foreach (playablefaction faction in globals.playablefactions)
                                {
                                    if (affilist.Contains(faction.factionname))
                                    {
                                        List<string> facstructs = faction.factories;
                                        if (SpaceRadioButton.Checked)
                                        {
                                            facstructs = faction.shipyards;
                                        }
                                        foreach (string structure in facstructs)
                                        {
                                            if (unit.FullStrucutures.Contains(structure) && !structurelist.Contains(structure))
                                            {
                                                structurelist.Add(structure);
                                                if (firststruct) firststruct = false;
                                                else structurefield += " | ";
                                                structurefield += structure;
                                            }
                                        }
                                    }
                                }
                            }
                            else
                            {
                                unit.UsedStrucutures.Clear();
                                unit.FullStrucutures.Clear();
                                foreach (ListBox control in UnitAffilPanel.Controls.OfType<ListBox>())
                                {
                                    foreach (string structure in control.SelectedItems)
                                    {
                                        if (affilist.Contains(control.Tag))
                                        {
                                            if (!structurelist.Contains(structure))
                                            {
                                                structurelist.Add(structure);
                                                if (firststruct) firststruct = false;
                                                else structurefield += " | ";
                                                structurefield += structure;
                                                unit.UsedStrucutures.Add(structure);
                                            }
                                        }
                                        unit.FullStrucutures.Add(structure);
                                    }
                                }
                                if (InfluenceCheckBox.Checked)
                                {
                                    string[] dummies = { "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE", "TEN" };
                                    string influencers = "";
                                    int mininf = (int)InfluenceNumericUpDown.Value - 1;
                                    for (int j = mininf; j < 10; j++)
                                    {
                                        if (j != mininf) influencers += " | ";
                                        influencers += "INFLUENCE_" + dummies[j];
                                    }
                                    if (influencers != "")
                                    {
                                        if (firststruct) firststruct = false;
                                        else structureSuffix += " |\r\n";
                                        structureSuffix += influencers;
                                    }
                                }
                            }

                            if (SpaceRadioButton.Checked)
                            {
                                if (firststruct) firststruct = false;
                                else structureSuffix += ",\r\n";
                                structureSuffix += "AI_Category_Dummy | ";
                                if (FilterComboBox.Visible && unit.level != FilterComboBox.SelectedIndex + 1)
                                {
                                    unit.corporations = "";
                                    unit.level = FilterComboBox.SelectedIndex + 1;
                                }

                                if (unit.corporations == "")
                                {
                                    if (unit.level == 1) unit.corporations = "Non_Capital_Category_Dummy";
                                    else if (unit.level == 2) unit.corporations = "Heavy_Frigate_Category_Dummy";
                                    else if (unit.level == 3) unit.corporations = "Capital_Category_Dummy";
                                    else if (unit.level == 4) unit.corporations = "Dreadnought_Category_Dummy";
                                }
                                structureSuffix += unit.corporations;

                                bool has_crew = false;
                                string checkval = "[\"" + unit.unitname.ToUpper() + "\"]";
                                string[] rosterset = File.ReadAllLines(getModFile("Scripts\\Library\\roster-sets\\INFLUENCE.lua", entities));
                                foreach (string line in rosterset)
                                {
                                    if (line.Contains(checkval))
                                    {
                                        has_crew = true;
                                        break;
                                    }
                                }
                                if (!has_crew)
                                {
                                    foreach (string faction in affilist)
                                    {
                                        has_crew = false;
                                        string rosterpath = getModFile("Scripts\\Library\\roster-sets\\" + faction.ToUpper() + ".lua", entities);
                                        if (File.Exists(rosterpath)) //Actives but nonplayable do not have or need this
                                        {
                                            rosterset = File.ReadAllLines(getModFile(rosterpath, entities));
                                            foreach (string line in rosterset)
                                            {
                                                if (line.Contains(checkval))
                                                {
                                                    has_crew = true;
                                                    break;
                                                }
                                            }
                                            if (!has_crew)
                                            {
                                                if (!rosterset[rosterset.Length - 2].Contains(",")) rosterset[rosterset.Length - 2] += ",";
                                                rosterset[rosterset.Length - 1] = "    " + checkval + " = " + unit.crew.ToString() + ",";
                                                rosterset = rosterset.Append("}").ToArray();
                                                File.WriteAllLines(ConvertMainPathToMod(rosterpath), rosterset);
                                            }
                                        }
                                    }
                                }
                            }
                            else
                            {
                                if (unit.corporations != "")
                                {
                                    if (firststruct) firststruct = false;
                                    else structureSuffix += " |\r\n";
                                    structureSuffix += unit.corporations;
                                }
                                if (unit.office != "")
                                {
                                    if (firststruct) firststruct = false;
                                    else structureSuffix += ",\r\n";
                                    structureSuffix += unit.office;

                                    foreach (playablefaction faction in globals.playablefactions)
                                    {
                                        if (affilist.Contains(faction.factionname))
                                        {
                                            if (!faction.offices.Contains(unit.office) && !(structureSuffix.Contains(faction.offices[0])))
                                            {
                                                structureSuffix += " | " + faction.offices[0];
                                            }
                                        }
                                    }
                                }
                            }


                            XmlDocument doc = new XmlDocument();
                            doc.PreserveWhitespace = true;
                            string modfilepath = getModFile(unitlist[i].datafile, entities);
                            doc.Load(modfilepath);
                            XmlNode root = doc.DocumentElement;

                            XmlNodeList XMLunits = root.SelectNodes("descendant::" + unitlist[i].elementName);
                            foreach (XmlNode XMLunit in XMLunits)
                            {
                                if (XMLunit.Attributes[0].Value == unitname)
                                {
                                    WriteXMLTag("Affiliation", affils, doc, XMLunit);
                                    unit.affiliations = affilist;
                                    if (SuppressCheckBox.Checked)
                                    {
                                        WriteXMLTag("Tech_Level", "0", doc, XMLunit);
                                        unit.techlevel = 0;
                                        WriteXMLTag("Build_Initially_Locked", "No", doc, XMLunit);
                                        unit.locked = 0;
                                    }
                                    UnitLocksLabel.Text = "";
                                    if (PlanetTextBox.Text != "" || unit.planets.Length == 0)
                                    {
                                        WriteXMLTag("Required_Planets", PlanetTextBox.Text, doc, XMLunit);
                                        unit.planets = ReadWhiteSpaceAsCommas(PlanetTextBox.Text);
                                    }
                                    if ((unit.reqtemplate == "" || unit.reqtemplate == unitname))
                                    {
                                        WriteXMLTag("Required_Special_Structures", structurefield + structureSuffix, doc, XMLunit);
                                        unit.UsedStrucutures = structurelist;
                                    }
                                    else
                                    {
                                        templateUnit = unit.reqtemplate;
                                        templatePath = unit.reqfile;
                                        TemplateList.Add(unit.reqtemplate);
                                    }
                                    if (SpaceRadioButton.Checked) WriteXMLTag("Build_Tab_Space_Units", "Yes", doc, XMLunit);
                                    else WriteXMLTag("Build_Tab_Land_Units", "Yes", doc, XMLunit);

                                    unitlist[i] = unit;
                                    break;
                                }
                            }

                            doc.Save(ConvertMainPathToMod(unitlist[i].datafile));
                            if (templateUnit != "")
                            {
                                for (int j = 0; j < unitlist.Count; j++)
                                {
                                    if (unitlist[j].unitname == templateUnit)
                                    {
                                        unit abstraction = unitlist[j];
                                        foreach (string reqstru in abstraction.UsedStrucutures)
                                        {
                                            if (!structurelist.Contains(reqstru))
                                            {
                                                structurelist.Add(reqstru);
                                                if (firststruct) firststruct = false;
                                                else structurefield += " | ";
                                                structurefield += reqstru;
                                            }
                                        }
                                        abstraction.UsedStrucutures = structurelist;
                                        unitlist[j] = abstraction; //C# insists this must be 3 separate commands and not unitlist[j] = structurelist
                                        break;
                                    }
                                }

                                modfilepath = getModFile(templatePath, entities);
                                doc.Load(modfilepath);
                                root = doc.DocumentElement;

                                XMLunits = root.SelectNodes("descendant::" + unitlist[i].elementName); //Assuming the template has the same tag may be a problem, but is not that likely to be
                                bool notfound = true;

                                foreach (XmlNode XMLunit in XMLunits)
                                {
                                    if (XMLunit.Attributes[0].Value == templateUnit)
                                    {
                                        notfound = false;
                                        WriteXMLTag("Required_Special_Structures", structurefield + structureSuffix, doc, XMLunit);
                                        break;
                                    }
                                }
                                doc.Save(ConvertMainPathToMod(templatePath));
                                if (notfound) MessageBox.Show("Could not find template " + templateUnit + ". Please tell a dev the elementName cannot be assumed");
                            }
                            if (GroundRadioButton.Checked)
                            {
                                List<string> doneunits = new List<string>();
                                foreach (string groundunit in unit.companyunits)
                                {
                                    if (!doneunits.Contains(groundunit))
                                    {
                                        doneunits.Add(groundunit);
                                        foreach (unit unitdata in entities.groundUnits) //Todo probably need to separate infantry and vehicles
                                        {
                                            if (unitdata.unitname == groundunit)
                                            {
                                                modfilepath = getModFile(unitdata.datafile, entities);
                                                doc.Load(modfilepath);
                                                root = doc.DocumentElement;
                                                XMLunits = root.SelectNodes("descendant::" + unitdata.elementName);
                                                foreach (XmlNode XMLunit in XMLunits)
                                                {
                                                    if (XMLunit.Attributes[0].Value == unitdata.unitname)
                                                    {
                                                        WriteXMLTag("Affiliation", affils, doc, XMLunit);
                                                        break;
                                                    }
                                                }
                                                doc.Save(ConvertMainPathToMod(unitdata.datafile));
                                            }
                                        }
                                    }
                                }
                            }
                            unitlist[i] = unit;
                            break; //exit once you found the original unit in the outer loop
                        }
                    }
                }
                factiondoc.Save(ConvertMainPathToMod(getModFile("XML\\Factions.xml", entities))); //save bombard changes
                File.WriteAllLines(ConvertMainPathToMod(getModFile("Scripts\\Library\\CustomLibrary.lua", entities)), CustomLib);

                factiondoc = new XmlDocument();
                factiondoc.PreserveWhitespace = true;
                factiondoc.Load(getModFile("XML\\Structures\\GalacticCorporations.xml", entities));
                facroot = factiondoc.DocumentElement;
                List<string> CheapNames = new List<string>();
                List<List<string>> CheapAffils = new List<List<string>>();
                var corps = facroot.SelectNodes("descendant::SpecialStructure");
                foreach (XmlElement corp in corps)
                {
                    string corpname = corp.GetAttribute("Name");
                    if (corpname.Contains("_Cheap"))
                    {
                        CheapNames.Add(corpname.Replace("_Cheap", ""));
                        List<string> CheapAff = new List<string>();
                        XmlNode value = corp.SelectSingleNode("descendant::Affiliation");
                        if (!(value is null))
                        {
                            XmlNode aff = value.LastChild;
                            if (!(aff is null))
                            {
                                string[] split = fullTrim(aff.Value).Split(',');
                                foreach (string affil in split)
                                {
                                    CheapAff.Add(affil);
                                }
                            }
                            CheapAffils.Add(CheapAff);
                        }
                    }
                }
                foreach (XmlElement corp in corps)
                {
                    string corpname = corp.GetAttribute("Name");
                    if (!corpname.Contains("_Cheap") && !corpname.Contains("Cloning_HQ"))
                    {
                        XmlNode value = corp.SelectSingleNode("descendant::Abilities");
                        if (!(value is null))
                        {
                            value = value.SelectSingleNode("descendant::Reduce_Production_Price_Ability");
                            if (!(value is null))
                            {
                                string cats = value.SelectSingleNode("descendant::Applicable_Unit_Categories").InnerText;
                                if (cats == "")
                                {
                                    List<string> corpaffils = new List<string>();
                                    List<string> cheaps = new List<string>();
                                    string newcorpaffil = "";
                                    bool firstcorp = true;
                                    for (int i = 0; i < CheapNames.Count; i++)
                                    {
                                        if (CheapNames[i] == corpname)
                                        {
                                            cheaps = CheapAffils[i];
                                            break;
                                        }
                                    }
                                    string[] discounts = ReadXMLCSString(value.SelectSingleNode("descendant::Applicable_Unit_Types").InnerText);

                                    foreach (unit unit in entities.spaceUnits)
                                    {
                                        if (discounts.Contains(unit.unitname))
                                        {
                                            foreach (string unitaffil in unit.affiliations)
                                            {
                                                if (!cheaps.Contains(unitaffil) && !corpaffils.Contains(unitaffil))
                                                {
                                                    if (firstcorp) firstcorp = false;
                                                    else newcorpaffil += ", ";
                                                    newcorpaffil += unitaffil;
                                                    corpaffils.Add(unitaffil);
                                                }
                                            }
                                        }
                                    }
                                    foreach (unit unit in entities.groundCompanies)
                                    {
                                        if (discounts.Contains(unit.unitname))
                                        {
                                            foreach (string unitaffil in unit.affiliations)
                                            {
                                                if (!cheaps.Contains(unitaffil) && !corpaffils.Contains(unitaffil))
                                                {
                                                    if (firstcorp) firstcorp = false;
                                                    else newcorpaffil += ", ";
                                                    newcorpaffil += unitaffil;
                                                    corpaffils.Add(unitaffil);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                factiondoc.Save(ConvertMainPathToMod(getModFile("XML\\Structures\\GalacticCorporations.xml", entities)));
            }
            else if (UnitTabControl.SelectedIndex == 1)// unit stats section
            {
                for (int i = 0; i < unitlist.Count; i++)
                {
                    if (unitlist[i].unitname == (String)AffilListBox.SelectedItem)
                    {
                        int count = unitlist[i].variantchain.Count;
                        unit[] templates = new unit[count + 1];
                        for (int j = 0; j < count; j++)
                        {
                            for (int k = 0; k < entities.objects.Count; k++)
                            {
                                if (entities.objects[k].unitname == unitlist[i].variantchain[j])
                                {
                                    templates[j] = entities.objects[k];
                                    break;
                                }
                            }
                        }
                        templates[count] = unitlist[i];

                        for (int j = count; j >= 0; j--)
                        {
                            bool MainUnit = j == count;
                            bool changed = false;
                            unit unit = templates[j];
                            XmlDocument doc = new XmlDocument();
                            doc.PreserveWhitespace = true;
                            string modfilepath = getModFile(unit.datafile, entities);
                            doc.Load(modfilepath);
                            XmlNodeList XMLunits = doc.DocumentElement.SelectNodes("descendant::" + unit.elementName);
                            XmlNode XMLunit = XMLunits[0];
                            foreach (XmlNode XMLunidad in XMLunits)
                            {
                                if (XMLunidad.Attributes[0].Value == unit.unitname)
                                {
                                    XMLunit = XMLunidad;
                                    break;
                                }
                            }

                            if (PopBox.Enabled && PopBox.Value != unit.pop && (MainUnit && (!StatTemplateCheckBox.Checked || unit.pop_baseID < 0) || templates[count].pop_baseID == j))
                            {
                                unit.pop = (int)PopBox.Value;
                                if (MainUnit)
                                {//Desync from variant chain if editing main
                                    unit.pop_baseID = -1;
                                    templates[count].pop_baseID = -1;
                                }
                                //todo if I hate myself, redo variant chains for things that inherit from the MainUnit so people get it within this session instead of having to restart the program
                                for (int k = 0; k < unitlist.Count; k++) //Update the stats of anything that pulls stats from it
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if(unit2.variantchain[l] == unit.unitname && unit2.pop_baseID == l)
                                        {
                                            unit2.pop = unit.pop;
                                            break;
                                        }
                                    } 
                                }
                                WriteXMLTag("Population_Value", unit.pop.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (CostBox.Enabled && CostBox.Value != unit.cost && (MainUnit && (!StatTemplateCheckBox.Checked || unit.cost_baseID < 0) || templates[count].cost_baseID == j))
                            {
                                unit.cost = (int)CostBox.Value;
                                if (MainUnit)
                                {
                                    unit.cost_baseID = -1;
                                    templates[count].cost_baseID = -1;
                                }
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.cost_baseID == l)
                                        {
                                            unit2.cost = unit.cost;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Build_Cost_Credits", unit.cost.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (BuildTimeBox.Enabled && BuildTimeBox.Value != unit.buildtime && (MainUnit && (!StatTemplateCheckBox.Checked || unit.buildtime_baseID < 0) || templates[count].buildtime_baseID == j))
                            {
                                unit.buildtime = (int)BuildTimeBox.Value;
                                if (MainUnit)
                                {
                                    unit.buildtime_baseID = -1;
                                    templates[count].buildtime_baseID = -1;
                                }
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.buildtime_baseID == l)
                                        {
                                            unit2.buildtime = unit.buildtime;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Build_Time_Seconds", unit.buildtime.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (MaintenanceBox.Enabled && MaintenanceBox.Visible && MaintenanceBox.Value != (decimal)unit.maintenance && (MainUnit && (!StatTemplateCheckBox.Checked || unit.maintenance_baseID < 0) || templates[count].maintenance_baseID == j))
                            {
                                unit.maintenance = (int)MaintenanceBox.Value;
                                if (MainUnit)
                                {
                                    unit.maintenance_baseID = -1;
                                    templates[count].maintenance_baseID = -1;
                                }
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.maintenance_baseID == l)
                                        {
                                            unit2.maintenance = unit.maintenance;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Maintenance_Cost", unit.maintenance.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (BountyBox.Enabled && BountyBox.Visible && BountyBox.Value != unit.bounty && (MainUnit && (!StatTemplateCheckBox.Checked || unit.bounty_baseID < 0) || templates[count].bounty_baseID == j))
                            {
                                unit.bounty = (int)BountyBox.Value;
                                if (MainUnit)
                                {
                                    unit.bounty_baseID = -1;
                                    templates[count].bounty_baseID = -1;
                                }
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.bounty_baseID == l)
                                        {
                                            unit2.bounty = unit.bounty;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Override_Bounty_SP", unit.bounty.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            int GUIrow = 0;
                            if (GUIRowComboBox.SelectedIndex == 0) GUIrow = 1;
                            if (GUIRowComboBox.Enabled && GUIrow != unit.gui_row && (MainUnit && (!StatTemplateCheckBox.Checked || unit.gui_row_baseID < 0) || templates[count].gui_row_baseID == j))
                            {
                                unit.gui_row = GUIrow;
                                if (MainUnit)
                                {
                                    unit.gui_row_baseID = -1;
                                    templates[count].gui_row_baseID = -1;
                                }
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.gui_row_baseID == l)
                                        {
                                            unit2.gui_row = unit.gui_row;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("GUI_Row", unit.gui_row.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (CPBox.Enabled && (float)CPBox.Value != unit.cp && (MainUnit && (!StatTemplateCheckBox.Checked || unit.cp_baseID < 0) || templates[count].cp_baseID == j))
                            {
                                unit.cp = (float)CPBox.Value;
                                if (MainUnit)
                                {
                                    unit.cp_baseID = -1;
                                    templates[count].cp_baseID = -1;
                                }
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.cp_baseID == l)
                                        {
                                            unit2.cp = unit.cp;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("AI_Combat_Power", unit.cp.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (hpBox.Enabled && hpBox.Value != unit.hp && (MainUnit && unit.hp_baseID < 0 || templates[count].hp_baseID == j))
                            {
                                unit.hp = (int)hpBox.Value;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.hp_baseID == l)
                                        {
                                            unit2.hp = unit.hp;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Tactical_Health", unit.hp.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (ATypeComboBox.Enabled && ATypeComboBox.Text != unit.armor_type && (MainUnit && unit.atype_baseID < 0 || templates[count].atype_baseID == j))
                            {
                                unit.armor_type = ATypeComboBox.Text;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.atype_baseID == l)
                                        {
                                            unit2.armor_type = unit.armor_type;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Armor_Type", unit.armor_type, doc, XMLunit);
                                changed = true;
                            }

                            if (ShieldBox.Enabled && ShieldBox.Value != unit.shield && (MainUnit && unit.shield_baseID < 0 || templates[count].shield_baseID == j))
                            {
                                unit.shield = (int)ShieldBox.Value;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.shield_baseID == l)
                                        {
                                            unit2.shield = unit.shield;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Shield_Points", unit.shield.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (STypeComboBox.Enabled && STypeComboBox.Text != unit.shield_type && (MainUnit && unit.stype_baseID < 0 || templates[count].stype_baseID == j))
                            {
                                unit.shield_type = STypeComboBox.Text;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.stype_baseID == l)
                                        {
                                            unit2.shield_type = unit.shield_type;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Shield_Armor_Type", unit.shield_type, doc, XMLunit);
                                changed = true;
                            }

                            if (RegenBox.Enabled && RegenBox.Value != (decimal)unit.regen && (MainUnit && unit.regen_baseID < 0 || templates[count].regen_baseID == j))
                            {
                                unit.regen = (float)RegenBox.Value;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.regen_baseID == l)
                                        {
                                            unit2.regen = unit.regen;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Shield_Refresh_Rate", unit.regen.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (unit.icon.ToUpper() != (string)IconPictureBox.Tag)
                            {
                                WriteXMLTag("Icon_Name", (string)IconPictureBox.Tag, doc, XMLunit);
                                changed = true;
                            }

                            if (SpeedBox.Enabled && SpeedBox.Value != (decimal)unit.speed && (MainUnit && unit.speed_baseID < 0 || templates[count].speed_baseID == j))
                            {
                                unit.speed = (float)SpeedBox.Value;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.speed_baseID == l)
                                        {
                                            unit2.speed = unit.speed;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Max_Speed", unit.speed.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (MinSpeedBox.Enabled && MinSpeedBox.Visible && MinSpeedBox.Value != (decimal)unit.min_speed && (MainUnit && unit.min_speed_baseID < 0 || templates[count].min_speed_baseID == j))
                            {
                                unit.min_speed = (float)MinSpeedBox.Value;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.min_speed_baseID == l)
                                        {
                                            unit2.min_speed = unit.min_speed;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Min_Speed", unit.min_speed.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (TurnBox.Enabled && TurnBox.Value != (decimal)unit.turn && (MainUnit && unit.turn_baseID < 0 || templates[count].turn_baseID == j))
                            {
                                unit.turn = (float)TurnBox.Value;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.turn_baseID == l)
                                        {
                                            unit2.turn = unit.turn;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Max_Rate_Of_Turn", unit.turn.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (AccelBox.Enabled && AccelBox.Value != (decimal)unit.accel && (MainUnit && unit.accel_baseID < 0 || templates[count].accel_baseID == j))
                            {
                                unit.accel = (float)AccelBox.Value;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.accel_baseID == l)
                                        {
                                            unit2.accel = unit.accel;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("OverrideAcceleration", unit.accel.ToString(), doc, XMLunit);
                                if (SpaceRadioButton.Checked) WriteXMLTag("OverrideDeceleration", (unit.accel * 2).ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (ConcurrentBox.Enabled && ConcurrentBox.Visible && ConcurrentBox.Value != unit.limit_concurrent && (MainUnit && unit.concurrent_baseID < 0 || templates[count].concurrent_baseID == j))
                            {
                                unit.limit_concurrent = (int)ConcurrentBox.Value;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.concurrent_baseID == l)
                                        {
                                            unit2.limit_concurrent = unit.limit_concurrent;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Build_Limit_Current_Per_Player", unit.limit_concurrent.ToString(), doc, XMLunit);
                                changed = true;
                            }

                            if (LifetimeBox.Enabled && LifetimeBox.Visible && LifetimeBox.Value != unit.limit_lifetime && (MainUnit && unit.lifetime_baseID < 0 || templates[count].lifetime_baseID == j))
                            {
                                unit.limit_lifetime = (int)LifetimeBox.Value;
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    unit unit2 = unitlist[k];
                                    for (int l = 0; l < unit2.variantchain.Count; l++)
                                    {
                                        if (unit2.variantchain[l] == unit.unitname && unit2.lifetime_baseID == l)
                                        {
                                            unit2.limit_lifetime = unit.limit_lifetime;
                                            break;
                                        }
                                    }
                                }
                                WriteXMLTag("Build_Limit_Lifetime_Per_Player", unit.limit_lifetime.ToString(), doc, XMLunit);
                                changed = true;
                            }


                            if (MainUnit)
                            {
                                string[] textfile = LoadText();
                                string[] strings = SplitXMLWhitespaceList(unit.tooltip);
                                foreach (string TextID in strings)
                                {
                                    if (ATypeComboBox.Visible && (TextID.Contains("_HULL") || TextID.Contains("_HEALTH"))) {
                                        string corenne = "";
                                        if (SpaceRadioButton.Checked) corenne += "Hull: ";
                                        else corenne += "Health: ";
                                        corenne += hpBox.Value.ToString() + ArmorTypeString(unit.armor_type);

                                        textfile = SetTextID(textfile, TextID, corenne);
                                    }
                                    else if (STypeComboBox.Visible && TextID.Contains("_SHIELD"))
                                    {
                                        string corenne = "Shields: " +ShieldBox.Value.ToString() + " / [" + RegenBox.Value.ToString("0.#") + "/R]" + ArmorTypeString(unit.shield_type);
                                        textfile = SetTextID(textfile, TextID, corenne);
                                    }
                                    else if (SpeedBox.Visible && TextID.Contains("_MOVE"))
                                    {
                                        string corenne = "Speed: " + SpeedBox.Value.ToString("0.0#");
                                        if (AccelBox.Visible && AccelBox.Enabled) corenne += " | Accel: " + AccelBox.Value.ToString("0.0##");
                                        if (TurnBox.Visible && TurnBox.Enabled) corenne += " | Turn: " + TurnBox.Value.ToString("0.0");
                                        textfile = SetTextID(textfile, TextID, corenne);
                                    }
                                    else if (ConcurrentBox.Visible && ConcurrentBox.Enabled && TextID.Contains("_BUILDLIMIT"))
                                    {//TODO most infantry have (requires someone). Also it's Lua
                                        string corenne = "Build Limit: " + ConcurrentBox.Value.ToString() + " | Lifetime: ";
                                        if (LifetimeBox.Visible && LifetimeBox.Enabled) corenne += LifetimeBox.Value.ToString();
                                        else corenne += "∞";
                                        textfile = SetTextID(textfile, TextID, corenne);
                                    }
                                }

                                SaveText(textfile);
                            }

                            if (changed) {
                                doc.Save(ConvertMainPathToMod(unit.datafile));
                                for (int k = 0; k < unitlist.Count; k++)
                                {
                                    if (unitlist[k].unitname == unit.unitname)
                                    {
                                        unitlist[k] = unit;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            else if (UnitTabControl.SelectedIndex == 2 || UnitTabControl.SelectedIndex == 3) //unit/hero copy. Very similar operation
            {
                bool unitmode = UnitTabControl.SelectedIndex == 2;
                //Todo check that unit name is free, new unit/hp files are free
                //todo give up if infantry (or anything with a company spawner is selected. Just in deep copy, I guess?
                if (unitmode && AffilListBox.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a unit to copy.");
                    return;
                }
                if (!unitmode)
                {
                    if (BaseHeroTextBox.Text == "")
                    {
                        MessageBox.Show("Please select a base unit for the hero.");
                        return;
                    }
                    if (CopyHeroNameTextBox.Text == "")
                    {
                        MessageBox.Show("A hero name must be chosen.");
                        return;
                    }
                    unit exist = entities.objects.FirstOrDefault(s => string.Equals(s.unitname, CopyHeroNameTextBox.Text, StringComparison.OrdinalIgnoreCase));
                    if (!(exist.unitname is null))
                    {
                        MessageBox.Show("A unit called " + exist.unitname + " already exists. Please choose a unique name.");
                        return;
                    }
                    if (!globals.NewHeroGroundMode && FlagshipTextBox.Text.Contains("SHIPNAMEHERE"))
                    {
                        DialogResult result = MessageBox.Show("No name has been supplied for the flagship. Continue anyway?", "Tilotny", MessageBoxButtons.YesNo);
                        if (result == DialogResult.No) return;
                    }
                    if (globals.NewHeroGroundMode && DropshipComboBox.Text == "")
                    {
                        MessageBox.Show("A transport must be selected for ground heroes");
                        return;
                    }
                }

                string unitfile;
                if (unitmode && NewUnitFileCheckBox.Checked)
                {
                    if (NewUnitFileTextBox.Text == "")
                    {
                        MessageBox.Show("A name for the new unit file must be supplied");
                        return;
                    }
                    string xml = NewUnitFileTextBox.Text + ".xml";
                    unitfile = ConvertMainPathToMod("\\Data\\XML\\Units\\" + xml, true);
                    Directory.CreateDirectory(UpOneFolder(unitfile));
                    File.WriteAllText(unitfile, "<?xml version='1.0' encoding='ASCII'?>\n<" + NewUnitFileTextBox.Text + ">\n\t\n</" + NewUnitFileTextBox.Text + ">"); //Could use XML functions too
                    UnitCopyFileComboBox.Items.Add(xml);
                    UnitCopyFileComboBox.SelectedItem = xml;

                    XmlDocument newdoc = new XmlDocument();
                    newdoc.PreserveWhitespace = true;
                    newdoc.Load(getModFile("XML\\GameObjectFiles.xml", entities));
                    XmlNode newroot = newdoc.DocumentElement;
                    XmlElement newelem = newdoc.CreateElement("File");
                    newelem.InnerText = "Units\\" + xml;
                    newroot.AppendChild(newelem);
                    XmlNode linebreak = newdoc.CreateTextNode("\n");
                    newroot.AppendChild(linebreak);
                    newdoc.Save(ConvertMainPathToMod("\\Data\\XML\\GameObjectFiles.xml", true));

                    NewUnitFileCheckBox.Checked = false;
                    UnitCopyFileComboBox.SelectedItem = NewUnitFileTextBox.Text;
                    NewUnitFileTextBox.Text = "";
                }
                else if (!unitmode && NewHeroFileCheckBox.Checked)
                {
                    if (NewHeroFileTextBox.Text == "")
                    {
                        MessageBox.Show("A name for the new unit file must be supplied");
                        return;
                    }
                    string xml = NewHeroFileTextBox.Text + ".xml";
                    unitfile = ConvertMainPathToMod("\\Data\\XML\\Heroes\\" + xml, true);
                    Directory.CreateDirectory(UpOneFolder(unitfile));
                    File.WriteAllText(unitfile, "<?xml version='1.0' encoding='ASCII'?>\n<" + NewHeroFileTextBox.Text + ">\n\t\n</" + NewHeroFileTextBox.Text + ">"); //Could use XML functions too
                    HeroCopyFileComboBox.Items.Add(xml);
                    HeroCopyFileComboBox.SelectedItem = xml;

                    XmlDocument newdoc = new XmlDocument();
                    newdoc.PreserveWhitespace = true;
                    newdoc.Load(getModFile("XML\\GameObjectFiles.xml", entities));
                    XmlNode newroot = newdoc.DocumentElement;
                    XmlElement newelem = newdoc.CreateElement("File");
                    newelem.InnerText = "Heroes\\" + xml;
                    newroot.AppendChild(newelem);
                    XmlNode linebreak = newdoc.CreateTextNode("\n");
                    newroot.AppendChild(linebreak);
                    newdoc.Save(ConvertMainPathToMod("\\Data\\XML\\GameObjectFiles.xml", true));

                    NewHeroFileCheckBox.Checked = false;
                    HeroCopyFileComboBox.SelectedItem = NewUnitFileTextBox.Text;
                    NewHeroFileTextBox.Text = "";
                }
                else
                {
                    if (unitmode) unitfile = getModFile("XML\\units\\" + (string)UnitCopyFileComboBox.SelectedItem, entities); //todo might need some help
                    else unitfile = getModFile("XML\\Heroes\\" + (string)HeroCopyFileComboBox.SelectedItem, entities);
                }

                unit baseunit = unitlist.FirstOrDefault(x => x.unitname == (string)AffilListBox.SelectedItem); //it must exist if it was on the list
                if (!unitmode) baseunit = entities.objects.FirstOrDefault(x => x.unitname == BaseHeroTextBox.Text);
                List<string> CopyUnits = new List<string>(); //Find all dependent units
                List<string> CopyStrings = new List<string>();
                List<string> CopiedStrings = new List<string>();
                List<string> CopyHPs = new List<string>();
                List<string> CopiedHPs = new List<string>();

                string[] textfile = LoadText();
                //todo read text files from unit if this is a company.
                string[] CopyUnitHPs = new string[0];
                string[] CopyUnitTooltips = new string[0];
                string[] CopyUnitNewNames = new string[1];
                if (unitmode && UnitNewStatsCheckBox.Checked)
                {
                    CopyUnits = GetCopyUnits(baseunit.unitname, entities);
                    CopyUnitHPs = new string[CopyUnits.Count];
                    CopyUnitTooltips = new string[CopyUnits.Count];
                    CopyUnitNewNames = new string[CopyUnits.Count];
                    for (int i = 0; i < CopyUnits.Count; i++)
                    {
                        string CopyUnit = CopyUnits[i];
                        unit unit = entities.objects.FirstOrDefault(x => x.unitname == CopyUnit);

                        if (i == 0) CopyUnitNewNames[0] = CopyUnitNameTextBox.Text;
                        else CopyUnitNewNames[i] = FindNewUnitID(CopyUnit, entities);

                        string nameid = unit.usernameID;
                        if (!CopyStrings.Contains(nameid))
                        {
                            CopyStrings.Add(nameid);
                            nameid = FindNewStringID(nameid, entities);
                            CopiedStrings.Add(nameid);
                            if (i == 0) textfile = SetTextID(textfile, nameid, CopyUnitUsernameTextBox.Text);
                            else textfile = SetTextID(textfile, nameid, unit.username);
                        }

                        CopyUnitHPs[i] = "";

                        string[] tooltip = SplitXMLWhitespaceList(unit.tooltip);
                        string spacer = "\t\t\t";
                        if (tooltip.Length > 0) spacer = unit.tooltip.Substring(0, unit.tooltip.IndexOf(tooltip[0]));
                        CopyUnitTooltips[i] = "";
                        for (int j = 0; j < tooltip.Length; j++)
                        {
                            string tip = tooltip[j];
                            if (!(tip.Contains("_CAPABILIT") || tip.Contains("_BONUS_") || tip.Contains("_SEPARATOR_")))
                            {
                                if (!CopyStrings.Contains(nameid))
                                {
                                    string newid = FindNewStringID(tip, entities);
                                    CopyStrings.Add(tip);
                                    CopiedStrings.Add(newid);
                                    if (j == 0)
                                    {
                                        textfile = SetTextID(textfile, newid, CopyUnitDescTextBox.Text.Replace("\n", ""));
                                    }
                                    else textfile = SetTextID(textfile, newid, Find_Text_Entry(tip, entities));
                                    CopyUnitTooltips[i] += spacer + newid;
                                }
                                else
                                {
                                    int textid = CopyStrings.FindIndex(x => string.Equals(x, nameid, StringComparison.OrdinalIgnoreCase));
                                    CopyUnitTooltips[i] += spacer + CopiedStrings[textid];
                                }
                            }
                            else CopyUnitTooltips[i] += spacer + tip;
                        }

                        string hpfile;
                        if (NewUnitHPFileCheckBox.Checked)
                        {
                            if (NewUnitHPFileTextBox.Text == "")
                            {
                                MessageBox.Show("A name for the new hard point file must be supplied");
                                return;
                            }
                            string xml = NewUnitHPFileTextBox.Text + ".xml";
                            hpfile = ConvertMainPathToMod("\\Data\\XML\\Hardpoints\\" + xml);
                            Directory.CreateDirectory(UpOneFolder(hpfile));
                            File.WriteAllText(hpfile, "<?xml version='1.0' encoding='ASCII'?>\n<" + NewUnitHPFileTextBox.Text + ">\n\t\n</" + NewUnitHPFileTextBox.Text + ">"); //Could use XML functions too
                            UnitHPCopyFileComboBox.Items.Add(xml);
                            UnitHPCopyFileComboBox.SelectedItem = xml;

                            XmlDocument newdoc = new XmlDocument();
                            newdoc.PreserveWhitespace = true;
                            newdoc.Load(getModFile("XML\\HardPointDataFiles.xml", entities));
                            XmlNode newroot = newdoc.DocumentElement;
                            XmlElement newelem = newdoc.CreateElement("File");
                            newelem.InnerText = "HardPoints\\" + xml;
                            newroot.AppendChild(newelem);
                            XmlNode linebreak = newdoc.CreateTextNode("\n");
                            newroot.AppendChild(linebreak);
                            newdoc.Save(ConvertMainPathToMod("\\Data\\XML\\HardPointDataFiles.xml"));
                            NewUnitHPFileCheckBox.Checked = false;
                            UnitHPCopyFileComboBox.SelectedItem = NewUnitHPFileTextBox.Text;
                            NewUnitHPFileTextBox.Text = "";
                        }
                        else hpfile = getModFile("XML\\Hardpoints\\" + (string)UnitHPCopyFileComboBox.SelectedItem, entities); //todo might need some help

                        XmlDocument newhpdoc = new XmlDocument();
                        newhpdoc.PreserveWhitespace = true;
                        newhpdoc.Load(hpfile);
                        XmlNode hproot = newhpdoc.DocumentElement;

                        string hppath = "";
                        string hpsimple = "";
                        XmlDocument srchp = new XmlDocument();
                        srchp.PreserveWhitespace = true;
                        srchp.Load(hpfile);
                        XmlNode srcroot = srchp.DocumentElement;
                        XmlNodeList hpnodes = srcroot.ChildNodes;

                        //todo don't copy hardpoints for infantry. There's probably a better condition to use
                        //todo: hardpoints need to be added as new objects under entities.hardpoints eventually
                        if (!(unit.Hardpoints is null) && unit.unitclass != "TEXT_ENCYCLOPEDIA_CLASS_INFANTRY")
                        {
                            for (int hpid = 0; hpid < unit.Hardpoints.Length; hpid++)
                            {//If hashes were used, the whole hash table would have to be rebuilt.
                                string hp = unit.Hardpoints[hpid];
                                string newhp = FindNewHardpointName(hp, entities);
                                if (!CopyHPs.Contains(hp))
                                {
                                    hardpoint hardpoint = entities.hardpoints.FirstOrDefault(x => string.Equals(x.name, hp, StringComparison.OrdinalIgnoreCase));
                                    if (!(hardpoint.name is null) && hardpoint.name != "")
                                    {
                                        CopyHPs.Add(hp.ToLower());
                                        CopiedHPs.Add(newhp);
                                        if (hpid > 0) CopyUnitHPs[i] += ", ";
                                        CopyUnitHPs[i] += newhp;

                                        if (hppath != hardpoint.datafile)
                                        {
                                            hpsimple = hardpoint.datafile;
                                            hppath = getModFile("XML\\" + hpsimple, entities);
                                            srchp.Load(hppath);
                                            srcroot = srchp.DocumentElement;
                                            hpnodes = srcroot.ChildNodes;
                                        }

                                        foreach (XmlNode node in hpnodes)
                                        {
                                            if (!(node.Attributes is null) && node.Attributes.Count > 0 && node.Attributes[0].Value == hp)
                                            {
                                                XmlNode import = newhpdoc.ImportNode(node, true);
                                                import.Attributes[0].Value = newhp;
                                                hproot.AppendChild(import);
                                                XmlNode linebreak = newhpdoc.CreateTextNode("\n\n");
                                                hproot.AppendChild(linebreak);
                                                hardpoint.name = newhp;
                                                entities.hardpoints.Add(hardpoint);
                                                break;
                                            }
                                        }
                                    }
                                }
                                else
                                {
                                    int hpid2 = CopyHPs.FindIndex(x => string.Equals(x, hp, StringComparison.OrdinalIgnoreCase));
                                    CopyUnitHPs[i] += CopiedHPs[hpid2];
                                }
                            }
                            if (hpsimple != "") newhpdoc.Save(ConvertMainPathToMod(hpfile));
                        }
                    }
                }
                else
                {
                    if (unitmode)
                    {
                        CopyUnits.Add((string)AffilListBox.SelectedItem);
                        CopyUnitNewNames[0] = FindNewUnitID(CopyUnitNameTextBox.Text, entities);
                    }
                    else
                    {
                        CopyUnits.Add(BaseHeroTextBox.Text);
                        CopyUnitNewNames[0] = FindNewUnitID(CopyHeroNameTextBox.Text, entities);
                    }
                }


                XmlDocument savedoc = new XmlDocument();
                savedoc.PreserveWhitespace = true;
                savedoc.Load(unitfile);
                XmlNode saveroot = savedoc.DocumentElement;

                string groundObjPath = getModFile("Scripts\\Library\\GroundCompanyList.lua", entities);
                string[] groundObjs = new string[0];
                if (groundObjPath != "") groundObjs = File.ReadAllLines(groundObjPath);
                bool saveGroundObjs = false;

                string spaceObjPath = getModFile("Scripts\\Library\\GameObjectList.lua", entities);
                string[] spaceObjs = new string[0];
                if (spaceObjPath != "") spaceObjs = File.ReadAllLines(spaceObjPath);
                bool saveSpaceObjs = false;

                string spaceLibPath = getModFile("Scripts\\Library\\GameObjectLibrary.lua", entities);
                string[] spaceLibs = new string[0];
                if (spaceLibPath != "") spaceLibs = File.ReadAllLines(spaceObjPath);
                else
                {
                    spaceLibPath = getModFile("Scripts\\Library\\eawx-mod-" + entities.modid + "\\GameObjectLibrary.lua", entities);
                    if (spaceLibPath != "") spaceLibs = File.ReadAllLines(spaceLibPath);
                }
                int interdictStart = -1;
                int interdictEnd = -1;
                if (spaceLibs.Length > 0 )
                {
                    for(int j = 0; j < spaceLibs.Length; j++)
                    {
                        string line = spaceLibs[j];
                        if (interdictStart < 0)
                        {
                            if (line.Contains("Interdictors") && line.Contains("=")) interdictStart = j;
                        }
                        else
                        {
                            if (line.Contains("}"))
                            {
                                interdictEnd = j;
                                break;
                            }
                        }
                    }
                }
                bool saveSpaceLibs = false;

                for (int i = 0; i < CopyUnits.Count; i++)
                {
                    string CopyUnit = CopyUnits[i];
                    unit unit = entities.objects.FirstOrDefault(x => x.unitname == CopyUnit);

                    XmlDocument doc = new XmlDocument();
                    doc.PreserveWhitespace = true;
                    doc.Load(getModFile(unit.datafile, entities));
                    XmlNode root = doc.DocumentElement;
                    XmlNodeList unitnodes = root.ChildNodes;
                    foreach (XmlNode node in unitnodes)
                    {
                        if (!(node.Attributes is null) && node.Attributes.Count > 0 && node.Attributes[0].Value == unit.unitname)
                        {
                            XmlNode import = savedoc.ImportNode(node, true);
                            import.Attributes[0].Value = CopyUnitNewNames[i];
                            unit.unitname = CopyUnitNewNames[i];
                            if (unitmode && UnitNewStatsCheckBox.Checked)
                            {
                                int textid = CopyStrings.FindIndex(x => string.Equals(x, unit.usernameID, StringComparison.OrdinalIgnoreCase));
                                WriteXMLTag("Text_ID", CopiedStrings[textid], savedoc, import);
                                WriteXMLTag("Encyclopedia_Text", "\n" + CopyUnitTooltips[i] + "\n\t\t", savedoc, import);
                                if (i == 0) unit.username = CopyUnitUsernameTextBox.Text;
                                unit.usernameID = CopiedStrings[textid];
                                unit.tooltip = CopyUnitTooltips[i];
                                if (unit.Hardpoints.Length > 0)
                                {
                                    WriteXMLTag("HardPoints", CopyUnitHPs[i], savedoc, import);
                                }
                                unit.Hardpoints = ReadWhiteSpaceAsCommas(CopyUnitHPs[i]);
                                List<string> newcompany = new List<string>();
                                for (int compid = 0; compid < unit.companyunits.Count; compid++)
                                {
                                    int subid = CopyUnits.FindIndex(x => string.Equals(x, unit.companyunits[compid], StringComparison.OrdinalIgnoreCase));
                                    if(subid >= 0) newcompany.Add(CopyUnitNewNames[subid]);
                                }
                                if(newcompany.Count > 0) WriteXMLTag("Company_Units", SerializeStringArray(newcompany), savedoc, import);
                                unit.companyunits = newcompany;

                                int contain = CopyUnits.FindIndex(x => string.Equals(x, unit.container, StringComparison.OrdinalIgnoreCase));
                                if (contain >= 0)
                                {
                                    WriteXMLTag("Create_Team_Type", CopyUnitNewNames[contain], savedoc, import);
                                    unit.container = CopyUnitNewNames[contain];
                                }

                                //Decouple stats from templates on fields that are assumed to be synced with text
                                int nonzero = unit.hp;
                                if (nonzero < 0) nonzero = 0;
                                WriteXMLTag("Tactical_Health", nonzero.ToString(), savedoc, import);
                                nonzero = unit.shield;
                                if (nonzero < 0) nonzero = 0;
                                WriteXMLTag("Shield_Points", nonzero.ToString(), savedoc, import);
                                WriteXMLTag("Armor_Type", unit.armor_type.ToString(), savedoc, import);
                                WriteXMLTag("Shield_Armor_Type", unit.shield_type.ToString(), savedoc, import);
                                float nonzer = unit.regen;
                                if (nonzer < 0) nonzer = 0;
                                WriteXMLTag("Shield_Refresh_Rate", nonzer.ToString(), savedoc, import);
                                nonzer = unit.speed;
                                if (nonzer < 0) nonzer = 0;
                                WriteXMLTag("Max_Speed", nonzer.ToString(), savedoc, import);
                                nonzer = unit.turn;
                                if (nonzer < 0) nonzer = 0;
                                WriteXMLTag("Max_Rate_Of_Turn", nonzer.ToString(), savedoc, import);
                                nonzer = unit.accel;
                                if (nonzer < 0) nonzer = 0;
                                WriteXMLTag("OverrideAcceleration", nonzer.ToString(), savedoc, import);
                                nonzer = unit.min_speed;
                                if (nonzer < 0) nonzer = 0;
                                WriteXMLTag("Min_Speed", nonzer.ToString(), savedoc, import);
                                unit.hp_baseID = -1; //On the units in this session as well as the future
                                unit.shield_baseID = -1;
                                unit.atype_baseID = -1;
                                unit.stype_baseID = -1;
                                unit.regen_baseID = -1;
                                unit.speed_baseID = -1;
                                unit.turn_baseID = -1;
                                unit.accel_baseID = -1;
                                unit.min_speed_baseID = -1;
                                //todo build limits need some work to separate Lua from XML
                            }

                            //todo add to hero libraries. Read perceptions from full list iff economic hero

                            bool infantrymode = unit.categories.Contains("Infantry") || unit.categories.Contains("LandHero") || unit.categories.Contains("InfantryHero"); //LandHero switched to infantry hero between Rev 0.4 and FotR 1.4
                            XmlNode company = savedoc.CreateElement("HeroCompany");
                            bool template = entities.heroCompanies.Exists(s => s.unitname == "Template_Hero_Team");
                            List<string> heroaffils = new List<string>();
                            foreach(string faction in NewHeroAffilListBox.SelectedItems)
                            {
                                heroaffils.Add(faction);
                            }

                            if (!unitmode)
                            {
                                string unitid = FindNewStringID("TEXT_HERO_" + CopyHeroNameTextBox.Text.ToUpper(), entities);
                                textfile = SetTextID(textfile, unitid, CopyHeroUserNameTextBox.Text);
                                WriteXMLTag("Text_ID", unitid, savedoc, import);

                                string[] oldtooltip = SplitXMLWhitespaceList(unit.tooltip);
                                string spacer = "\t\t\t";
                                string newtooltip = "\n" + spacer + "TEXT_TOOLTIP_SEPARATOR_TRAITS_BLOCK";
                                spacer = "\n" + spacer;
                                bool boring = true;
                                if (TierBox.Value > 0)
                                {
                                    newtooltip += spacer + "TEXT_TOOLTIP_TRAIT_COMMAND_TIER_" + TierBox.Value.ToString("00");
                                    if (globals.NewHeroGroundMode) newtooltip += "_LAND";
                                    else newtooltip += "_SPACE";
                                    boring = false;
                                }
                                if (Command1ComboBox.SelectedIndex > -1)
                                {
                                    CommandTrait trait = (CommandTrait)Command1ComboBox.SelectedItem;
                                    newtooltip += spacer + trait.textID;
                                    boring = false;
                                }
                                if (Command2ComboBox.SelectedIndex > -1)
                                {
                                    CommandTrait trait = (CommandTrait)Command2ComboBox.SelectedItem;
                                    newtooltip += spacer + trait.textID;
                                    boring = false;
                                }
                                if (SpecializationComboBox.SelectedIndex > -1)
                                {
                                    Specialization spec = (Specialization)SpecializationComboBox.SelectedItem;
                                    newtooltip += spacer + spec.textID;
                                    boring = false;
                                }
                                if (boring) newtooltip += spacer + "TEXT_TOOLTIP_TRAIT_UNINTERESTING";
                                //If none, add no active traits
                                string nameid = FindNewStringID("TEXT_TOOLTIP_" + CopyHeroNameTextBox.Text.ToUpper(), entities);
                                textfile = SetTextID(textfile, nameid, CopyHeroDescTextBox.Text);
                                newtooltip += spacer + "TEXT_TOOLTIP_SEPARATOR_BIO_BLOCK" + spacer + nameid;
                                if (!globals.NewHeroGroundMode)
                                {
                                    nameid = FindNewStringID("TEXT_TOOLTIP_COMMAND_" + CopyHeroNameTextBox.Text.ToUpper(), entities);
                                    textfile = SetTextID(textfile, nameid, FlagshipTextBox.Text);
                                    newtooltip += spacer + "TEXT_TOOLTIP_SEPARATOR_COMMANDS_BLOCK" + spacer + nameid;
                                }
                                bool copyline = false;
                                for (int j = 0; j < oldtooltip.Length; j++)
                                {
                                    string tip = oldtooltip[j];
                                    if (tip.Contains("TEXT_TOOLTIP_SEPARATOR_STAT_BLOCK")) copyline = true;
                                    if (copyline)
                                    {
                                        string textval = Find_Text_Entry(tip, entities);
                                        if (infantrymode)
                                        {
                                            bool hpchanged = false;
                                            if (tip.Contains("_HEALTH"))
                                            {
                                                if (textval.Contains("(Infantry)") || textval.Contains("(Droid)"))
                                                {
                                                    hpchanged = true;
                                                    unit.armor_type = "ArmourG_Hero";
                                                    unit.hp = 150;
                                                    WriteXMLTag("Armor_Type", "ArmourG_Hero", savedoc, import);
                                                }
                                            }
                                            if ((!(tip.Contains("_CAPABILIT") || tip.Contains("_BONUS_") || tip.Contains("_SEPARATOR_")))) tip = FindNewStringID(tip, entities);
                                            if (hpchanged) textfile = SetTextID(textfile, tip, "Health: 150 (Hero)"); //Todo base on hp of unit somehow? especially for generic versions
                                            else textfile = SetTextID(textfile, tip, textval);
                                        }
                                        newtooltip += spacer + tip;
                                    }
                                }
                                newtooltip += "\n\t\t";
                                WriteXMLTag("Encyclopedia_Text", newtooltip, savedoc, import);
                                if (NewClassCheckBox.Checked)
                                {
                                    bool skip = false;
                                    foreach (classlabel clas in HeroClassComboBox.Items)
                                    {
                                        if (clas.clss == NewClassTextBox.Text)
                                        {
                                            skip = true;
                                            nameid = clas.id;
                                        }
                                    }
                                    if (!skip)
                                    {
                                        nameid = FindNewStringID("TEXT_ENCYCLOPEDIA_CLASS_" + NewClassTextBox.Text.ToUpper().Replace(" ", "_"), entities);
                                        textfile = SetTextID(textfile, nameid, NewClassTextBox.Text);
                                        classlabel nu = new classlabel
                                        {
                                            id = nameid,
                                            clss = NewClassTextBox.Text,
                                        };
                                        HeroClassComboBox.Items.Add(nu);
                                        HeroClassComboBox.SelectedItem = nu;
                                        NewClassCheckBox.Checked = false;
                                        NewClassTextBox.Text = "";
                                    }

                                }
                                else nameid = ((classlabel)HeroClassComboBox.SelectedItem).id;
                                WriteXMLTag("Encyclopedia_Unit_Class", nameid, savedoc, import);
                                WriteXMLTag("Icon_Name", (string)HeroIconPictureBox.Tag, savedoc, import);

                                if (GenericHeroCheckBox.Checked)
                                {
                                    WriteXMLTag("Show_Hero_Head", "No", savedoc, import);
                                    WriteXMLTag("Is_Generic_Hero", "Yes", savedoc, import);
                                    WriteXMLTag("Is_Named_Hero", "Yes", savedoc, import);
                                }
                                else
                                {
                                    WriteXMLTag("Is_Named_Hero", "Yes", savedoc, import);
                                    WriteXMLTag("Show_Hero_Head", "Yes", savedoc, import);
                                    WriteXMLTag("Is_Generic_Hero", "No", savedoc, import);
                                }
                                WriteXMLTag("Create_Team", "No", savedoc, import);

                                if (globals.NewHeroGroundMode)
                                {
                                    string highlight = "";
                                    if (UnderlayComboBox.SelectedIndex >= 0) highlight = (string)UnderlayComboBox.SelectedItem;
                                    WriteXMLTag("Highlight_Blob_Material_Name", highlight, savedoc, import);
                                }

                                if (!unit.flags.Contains("GTSImmune"))
                                {
                                    unit.flags.Add("GTSImmune");
                                    WriteXMLTag("Property_Flags", SerializeStringArray(unit.flags), savedoc, import);
                                }

                                if (infantrymode)
                                {
                                    for(int c = 0; c < unit.categories.Count; c++)
                                    {
                                        if(unit.categories[c] == "Infantry")
                                        {
                                            if (entities.version <= 34 || (entities.version <= 35 && entities.modid == "rev")) unit.categories[c] = "LandHero";
                                            else unit.categories[c] = "InfantryHero";
                                            WriteXMLTag("CategoryMask", SerializeStringArray(unit.categories), savedoc, import);
                                            break;
                                        }
                                    }

                                    for (int b = 0; b < unit.modebehaviors.Count; b++)
                                    {
                                        if (unit.modebehaviors[b] == "LAND_TEAM_INFANTRY_LOCOMOTOR")
                                        {
                                            unit.modebehaviors[b] = "WALK_LOCOMOTOR";
                                            WriteXMLTag("LandBehavior", SerializeStringArray(unit.modebehaviors), savedoc, import);
                                            break;
                                        }
                                    }

                                    int nonzero = unit.hp;
                                    if (nonzero < 0) nonzero = 0;
                                    WriteXMLTag("Tactical_Health", nonzero.ToString(), savedoc, import);
                                    nonzero = unit.shield;
                                    if (nonzero < 0) nonzero = 0;
                                    WriteXMLTag("Shield_Points", nonzero.ToString(), savedoc, import);
                                    WriteXMLTag("Armor_Type", unit.armor_type.ToString(), savedoc, import);
                                    WriteXMLTag("Shield_Armor_Type", unit.shield_type.ToString(), savedoc, import);
                                    float nonzer = unit.regen;
                                    if (nonzer < 0) nonzer = 0;
                                    WriteXMLTag("Shield_Refresh_Rate", nonzer.ToString(), savedoc, import);
                                    nonzer = unit.speed;
                                    if (nonzer < 0) nonzer = 0;
                                    WriteXMLTag("Max_Speed", nonzer.ToString(), savedoc, import);
                                    nonzer = unit.turn;
                                    if (nonzer < 0) nonzer = 0;
                                    WriteXMLTag("Max_Rate_Of_Turn", nonzer.ToString(), savedoc, import);
                                    nonzer = unit.accel;
                                    if (nonzer < 0) nonzer = 0;
                                    WriteXMLTag("OverrideAcceleration", nonzer.ToString(), savedoc, import);
                                    nonzer = unit.min_speed;
                                    if (nonzer < 0) nonzer = 0;
                                    WriteXMLTag("Min_Speed", nonzer.ToString(), savedoc, import);
                                    unit.hp_baseID = -1; //On the units in this session as well as the future
                                    unit.shield_baseID = -1;
                                    unit.atype_baseID = -1;
                                    unit.stype_baseID = -1;
                                    unit.regen_baseID = -1;
                                    unit.speed_baseID = -1;
                                    unit.turn_baseID = -1;
                                    unit.accel_baseID = -1;
                                    unit.min_speed_baseID = -1;
                                }


                                //sound override
                                if (SoundSourceTextBox.Text != "")
                                {
                                    unit soundbase = entities.objects.FirstOrDefault(x => x.unitname == SoundSourceTextBox.Text);
                                    if (soundbase.unitname == SoundSourceTextBox.Text) //Failure shouldn't be possible, but safety first
                                    {
                                        WriteXMLTag("SFXEvent_Select", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Select], savedoc, import);
                                        WriteXMLTag("SFXEvent_Move", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move], savedoc, import);
                                        WriteXMLTag("SFXEvent_Fleet_Move", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Fleet_Move], savedoc, import);
                                        WriteXMLTag("SFXEvent_Attack", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Attack], savedoc, import);
                                        WriteXMLTag("SFXEvent_Guard", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Guard], savedoc, import);
                                        WriteXMLTag("SFXEvent_Assist_Move", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Assist_Move], savedoc, import);
                                        WriteXMLTag("SFXEvent_Assist_Attack", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Assist_Attack], savedoc, import);
                                        WriteXMLTag("SFXEvent_Health_Low_Warning", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Health_Low_Warning], savedoc, import);
                                        WriteXMLTag("SFXEvent_Health_Critical_Warning", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Health_Critical_Warning], savedoc, import);
                                        WriteXMLTag("SFXEvent_Move_Into_Nebula", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move_Into_Nebula], savedoc, import);
                                        WriteXMLTag("SFXEvent_Move_Into_Asteroid_Field", soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move_Into_Asteroid_Field], savedoc, import);

                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Select] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Select];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Fleet_Move] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Fleet_Move];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Attack] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Attack];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Guard] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Guard];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Assist_Move] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Assist_Move];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Assist_Attack] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Assist_Attack];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Health_Low_Warning] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Health_Low_Warning];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Health_Critical_Warning] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Health_Critical_Warning];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move_Into_Nebula] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move_Into_Nebula];
                                        unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move_Into_Asteroid_Field] = soundbase.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move_Into_Asteroid_Field];

                                        XmlNodeList sfxes = import.SelectNodes("descendant::SFXEvent_Attack_Hardpoint");
                                        for (int j = 0; j < sfxes.Count; j++)
                                        {
                                            sfxes[j].ParentNode.RemoveChild(sfxes[j]);
                                        }

                                        sfxes = import.SelectNodes("descendant::SFXEvent_Hardpoint_Destroyed");
                                        for (int j = 0; j < sfxes.Count; j++)
                                        {
                                            sfxes[j].ParentNode.RemoveChild(sfxes[j]);
                                        }

                                        if(soundbase.SFXEvent_Attack_Hardpoint.Count == soundbase.SFXEvent_Attack_Hardpoint_Type.Count)
                                        {
                                            for (int j = 0; j < soundbase.SFXEvent_Attack_Hardpoint.Count; j++)
                                            {
                                                WriteXMLTag("SFXEvent_Attack_Hardpoint", soundbase.SFXEvent_Attack_Hardpoint_Type[j] + ", " + soundbase.SFXEvent_Attack_Hardpoint[j], savedoc, import, 2, false, true);
                                            }
                                        }
                                        

                                        if (soundbase.SFXEvent_Hardpoint_Destroyed.Count == soundbase.SFXEvent_Hardpoint_Destroyed_Type.Count)
                                        {
                                            for (int j = 0; j < soundbase.SFXEvent_Hardpoint_Destroyed.Count; j++)
                                            {
                                                WriteXMLTag("SFXEvent_Hardpoint_Destroyed", soundbase.SFXEvent_Hardpoint_Destroyed_Type[j] + ", " + soundbase.SFXEvent_Hardpoint_Destroyed[j], savedoc, import, 2, false, true);
                                            }
                                        }

                                        unit.SFXEvent_Attack_Hardpoint_Type = soundbase.SFXEvent_Attack_Hardpoint_Type;
                                        unit.SFXEvent_Hardpoint_Destroyed_Type = soundbase.SFXEvent_Hardpoint_Destroyed_Type;
                                    }
                                }

                                if (!unitmode && globals.NewHeroGroundMode)
                                {
                                    XmlAttribute attribute = savedoc.CreateAttribute("Name");
                                    attribute.Value = CopyUnitNewNames[0] + "_Team";

                                    company.Attributes.Append(attribute);

                                    company.AppendChild(savedoc.CreateTextNode("\n"));
                                    if (template) WriteXMLTag("Variant_Of_Existing_Type", "Template_Hero_Team", savedoc, import);
                                    WriteXMLTag("Text_ID", unitid, savedoc, company);
                                    WriteXMLTag("Encyclopedia_Text", newtooltip, savedoc, company);
                                    WriteXMLTag("Encyclopedia_Unit_Class", nameid, savedoc, company);
                                    WriteXMLTag("Icon_Name", (string)HeroIconPictureBox.Tag, savedoc, company);
                                    company.AppendChild(savedoc.CreateTextNode("\n"));
                                    if (!template)
                                    {
                                        WriteXMLTag("Population_Value", "1", savedoc, company);
                                        company.AppendChild(savedoc.CreateTextNode("\n"));
                                        WriteXMLTag("Behavior", "DUMMY_GROUND_COMPANY", savedoc, company);
                                    }
                                    WriteXMLTag("Company_Transport_Unit", DropshipComboBox.Text, savedoc, company);
                                    WriteXMLTag("Company_Units", CopyUnitNewNames[0], savedoc, company);
                                    company.AppendChild(savedoc.CreateTextNode("\n"));
                                    if (!template) WriteXMLTag("Is_Dummy", "Yes", savedoc, company);
                                    WriteXMLTag("Affiliation", SerializeStringArray(heroaffils), savedoc, company);
                                    if (!template)
                                    {
                                        WriteXMLTag("Damage", "1", savedoc, company);
                                        company.AppendChild(savedoc.CreateTextNode("\n"));
                                        WriteXMLTag("Tech_Level", "99", savedoc, company);
                                        WriteXMLTag("Is_Named_Hero", "Yes", savedoc, company);
                                    }
                                    company.AppendChild(savedoc.CreateTextNode("\n"));
                                    WriteXMLTag("SFXEvent_Build_Started", "RHD_Request_Assistance", savedoc, company);
                                    WriteXMLTag("SFXEvent_Build_Cancelled", "RHD_Request_Canceled", savedoc, company);
                                    WriteXMLTag("SFXEvent_Build_Complete", "", savedoc, company); //todo pull from company of sound source?
                                    WriteXMLTag("SFXEvent_Move", unit.BasicSFXEvents[(int)basicSoundTypes.SFXEvent_Move], savedoc, company);
                                    company.AppendChild(savedoc.CreateTextNode("\n"));
                                }
                            }

                            //todo handle hero affiliation
                            if(!unitmode && infantrymode)
                            {
                                WriteXMLTag("Affiliation", SerializeStringArray(heroaffils), savedoc, import);
                            }
                            else WriteXMLTag("Affiliation", "", savedoc, import);
                            unit.affiliations = new List<string>();

                            string libpath = getGroundUnitLibraryPath(CopyUnit, entities);
                            if (libpath != "")
                            {
                                string groundlib = File.ReadAllText(libpath);
                                foreach (string Copy in CopyUnits)
                                {
                                    groundlib = groundlib.Replace("\"" + CopyUnit + "\"", "\"" + CopyUnitNewNames[i] + "\"");
                                }
                                File.WriteAllText(ConvertMainPathToMod(libpath.Replace("\\" + CopyUnit + ".", "\\" + CopyUnitNewNames[i].ToUpper() + ".")), groundlib);
                                string checkstring = "\"" + CopyUnit.ToUpper() + "\"";
                                foreach (string line in groundObjs)
                                {
                                    if (line.Contains(checkstring))
                                    {
                                        groundObjs[0] += "[\"" + CopyUnitNewNames[i].ToUpper() + "\"] = true,";
                                        saveGroundObjs = true;
                                    }
                                }
                            }

                            libpath = getSpaceUnitLibraryPath(CopyUnit, entities);
                            if (libpath != "")
                            {
                                string spacelib = File.ReadAllText(libpath);
                                foreach (string Copy in CopyUnits)
                                {
                                    spacelib = spacelib.Replace("\"" + CopyUnit + "\"", "\"" + CopyUnitNewNames[i] + "\"");
                                }
                                File.WriteAllText(ConvertMainPathToMod(libpath.Replace("\\" + CopyUnit + ".", "\\" + CopyUnitNewNames[i].ToUpper() + ".")), spacelib);
                                string checkstring = "\"" + CopyUnit.ToUpper() + "\"";
                                foreach (string line in spaceObjs)
                                {
                                    if (line.Contains(checkstring))
                                    {
                                        spaceObjs[0] += "[\"" + CopyUnitNewNames[i].ToUpper() + "\"] = true,";
                                        saveSpaceObjs = true;
                                    }
                                }
                                if (spaceLibs.Length > 0)
                                {
                                    for (int k = interdictStart; k < interdictEnd; k++)
                                    {
                                        string line = spaceLibs[k];
                                        if (line.Contains("\"" + CopyUnit + "\""))
                                        {
                                            spaceLibs[interdictStart] += "\"" + CopyUnitNewNames[i] + "\",";
                                            saveSpaceLibs = true;
                                            break;
                                        }
                                    }
                                }
                            }

                            if (unitmode)
                            {
                                string lowername = CopyUnits[i].ToLower();
                                //string transport = unit.transport.ToLower(); only need this on the porting version
                                string path = getModFile("XML\\GameConstants.xml", entities);
                                XmlDocument consts = readModXmlOrMeg("XML\\GameConstants.xml", entities);
                                XmlNodeList listsets = consts.DocumentElement.SelectNodes("descendant::ShipNameTextFiles");
                                foreach (XmlNode listset in listsets)
                                {
                                    bool foundname = false;
                                    string[] types = ReadWhiteSpaceAsCommas(listset.InnerText);
                                    if (types.Length > 1)
                                    {
                                        for (int j = 0; j + 1 < types.Length; j += 2)
                                        {
                                            string low = types[j].ToLower();
                                            if (low == lowername)
                                            {
                                                string namepath = getModFile(RemoveTopLevelFolder(types[j + 1]), entities);
                                                if (File.Exists(namepath))
                                                {
                                                    XmlNode elem = consts.CreateElement("ShipNameTextFiles");
                                                    elem.InnerText = CopyUnitNewNames[i] + ",\t\t" + types[j + 1] + ",";
                                                    XmlNode constroot = consts.DocumentElement;
                                                    constroot.AppendChild(elem);
                                                    consts.Save(ConvertMainPathToMod("\\XML\\GameConstants.xml"));
                                                }
                                                foundname = true;
                                                break;
                                            }
                                        }
                                    }
                                    if (foundname) break;
                                }
                            }
                            else
                            {
                                libpath = getModFile("Scripts\\Library\\HeroFreeStorePlacements.lua", entities);
                                if (libpath != "")
                                {
                                    string[] herolib = File.ReadAllLines(libpath);
                                    herolib[0] += "[\"" + CopyHeroNameTextBox.Text.ToUpper();
                                    if(globals.NewHeroGroundMode) herolib[0] +="_TEAM\"]";
                                    herolib[0] += " = {nil, ";
                                    if (globals.NewHeroGroundMode) herolib[0] += "false";
                                    else herolib[0] += "true";
                                    herolib[0] += "},";
                                    File.WriteAllLines(ConvertMainPathToMod("Data\\Scripts\\Library\\HeroFreeStorePlacements.lua"), herolib);
                                }
                                if (infantrymode || heroaffils.Contains("EmpireoftheHand"))
                                {
                                    libpath = getModFile("Scripts\\Library\\HeroLibrary.lua", entities);
                                    if (libpath != "") //todo - space units may need this someday
                                    {
                                        string[] herolib = File.ReadAllLines(libpath);
                                        herolib[0] += "[\"" + CopyHeroNameTextBox.Text.ToUpper();
                                        if (globals.NewHeroGroundMode) herolib[0] += "_TEAM";
                                        herolib[0] += "\"] = {Type = \"";
                                        if (globals.NewHeroGroundMode) herolib[0] += "HeroCompany";
                                        else herolib[0] += "UniqueUnit";
                                        herolib[0] += "\", Text_ID = \"" + CopyHeroUserNameTextBox.Text;
                                        herolib[0] += "\", Icon_Name = \"" + unit.icon.ToUpper() + "\"";
                                        if (globals.NewHeroGroundMode) {
                                            herolib[0] += ", Company_Units = {[\"" + CopyHeroNameTextBox.Text.ToUpper();
                                            string serialized = ""; //Basically SerializeStringArray, but the individual strings are wrapped in quotes
                                            bool furst = true;
                                            foreach(string cat in unit.categories)
                                            {
                                                if (furst) furst = false;
                                                else serialized += ", ";
                                                serialized += "\"" + cat.ToUpper() + "\"";
                                            }
                                            herolib[0] += "\"] = {CategoryMask = {" + serialized + "}}}";
                                        }
                                        herolib[0] += "},";
                                        //["TRONOX_TEAM"] = {Type = "HeroCompany", Text_ID = "Tronox", Icon_Name = "I_BUTTON_SHELLHUTT2.TGA", Company_Units = {["TRONOX"] = {CategoryMask = {"INFANTRYHERO", "ANTIVEHICLE"}}}},
                                        //["PRINCE_MILITAIRE_JIEBAN_REN"] = {Type = "UniqueUnit", Text_ID = "Prince Militaire", Icon_Name = "I_BUTTON_PRINCE_MILITAIRE.TGA"},
                                        File.WriteAllLines(ConvertMainPathToMod("Data\\Scripts\\Library\\HeroLibrary.lua"), herolib);
                                    }
                                }
                            }

                            if (!unitmode)
                            {
                                XmlNode able = import.SelectSingleNode("descendant::Abilities");
                                bool replaceable = false;
                                if (unit.ability_baseID >= 0) //Pull ability from templates so non trait abilities are preserved
                                {
                                    try
                                    {
                                        string sourcename = unit.variantchain[unit.ability_baseID];
                                        unit sourceunit = entities.objects.FirstOrDefault(s => s.unitname == sourcename);
                                        XmlDocument abledoc = new XmlDocument();
                                        abledoc.PreserveWhitespace = true;
                                        abledoc.Load(getModFile(sourceunit.datafile, entities));
                                        XmlNode ableroot = abledoc.DocumentElement;
                                        XmlNodeList aunitnodes = ableroot.ChildNodes;
                                        foreach (XmlNode anode in aunitnodes)
                                        {
                                            if (!(anode.Attributes is null) && anode.Attributes.Count > 0 && anode.Attributes[0].Value == sourcename)
                                            {
                                                XmlNode aable = anode.SelectSingleNode("descendant::Abilities");
                                                able = savedoc.ImportNode(aable, true);
                                                replaceable = true;
                                                break;
                                            }
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        string visible = ex.Message;
                                    }
                                }
                                if (!(able is null))
                                {
                                    XmlNodeList abils = able.SelectNodes("*");
                                    for (int j = abils.Count - 1; j >= 0; j--)
                                    {
                                        XmlNode abil = abils[j];
                                        //Remove any trait based abilities and start from scratch
                                        if (abil.Name == "Combat_Bonus_Ability" || abil.Name == "Battlefield_Modifier_Ability" || abil.Name == "Reduce_Production_Price_Ability" || abil.Name == "Planet_Income_Bonus_Ability" || abil.Name == "Reduce_Production_Time_Ability" || abil.Name == "Bounty_On_Faction_Ability")
                                        {
                                            abils[j].ParentNode.RemoveChild(abils[j]);
                                        }
                                    }
                                }
                                else
                                { //if it is null, create
                                    able = savedoc.CreateElement("Abilities");
                                    XmlAttribute attribute = savedoc.CreateAttribute("SubObjectList");
                                    attribute.Value = "Yes";

                                    able.Attributes.Append(attribute);
                                    able.AppendChild(savedoc.CreateTextNode("\n"));
                                    replaceable = true;
                                }
                                if (TierBox.Value > 0 || Command1ComboBox.SelectedIndex > -1 || Command2ComboBox.SelectedIndex > -1)
                                {
                                    CommandTrait Nul = new CommandTrait
                                    {
                                        attack = 0,
                                        defense = 0,
                                        speed = 0,
                                        fow = 0,
                                    };
                                    CommandTrait one = Nul;
                                    if (Command1ComboBox.SelectedIndex > -1) one = (CommandTrait)Command1ComboBox.SelectedItem;
                                     CommandTrait two = Nul;
                                    if (Command2ComboBox.SelectedIndex > -1) two = (CommandTrait)Command2ComboBox.SelectedItem;
                                    WriteTierBonus(savedoc, able, globals.NewHeroGroundMode, (int)TierBox.Value, one, two);

                                    able.AppendChild(savedoc.CreateTextNode("\n"));
                                }
                                if (SpecializationComboBox.SelectedIndex > -1)
                                {
                                    WriteSpecialization(savedoc, able, globals.NewHeroGroundMode, (Specialization)SpecializationComboBox.SelectedItem);
                                }
                                //todo change comment on abilities line
                                if (replaceable)
                                {
                                    import.AppendChild(savedoc.CreateTextNode("\t\t"));
                                    import.AppendChild(able);
                                    import.AppendChild(savedoc.CreateTextNode("\n"));
                                }
                            }

                            foreach(ability able in unit.abilities)
                            {
                                for(int j = 0; j < able.applicable_types.Length; j++)
                                {
                                    if(String.Equals(able.applicable_types[j], CopyUnits[i], StringComparison.OrdinalIgnoreCase))
                                    {
                                        able.applicable_types[j] = CopyUnitNewNames[i];
                                        XmlNodeList ables = import.SelectNodes("descendant::Abilities");
                                        if (ables.Count > 0)
                                        {
                                            XmlNodeList abils = ables[0].SelectNodes("*");
                                            foreach (XmlNode abil in abils)
                                            {
                                                if (abil.Attributes[0].Value == able.name)
                                                {
                                                    WriteXMLTag("Applicable_Unit_Types", SerializeStringArray(able.applicable_types), savedoc, abil);
                                                    break;
                                                }
                                            }
                                        }
                                        break;
                                    }
                                }
                            }

                            unit.datafile = unitfile;
                            AddCopiedUnits(unit, CopyUnits[i]);

                            if (unit.reqtemplate == baseunit.unitname) unit.reqtemplate = unit.unitname; //If the unit defined its own required structures, update the new unit to also do so in memory
                            entities.objects.Add(unit);
                            if (unitmode)
                            {
                                if (SpaceHeroRadioButton.Checked) entities.spaceUnits.Add(unit);
                                else if (GroundRadioButton.Checked) entities.groundCompanies.Add(unit);
                            }
                            else
                            {
                                if (globals.NewHeroGroundMode) entities.groundHeroes.Add(unit);
                                else entities.spaceHeroes.Add(unit);
                                //todo should create companies for ground units
                            }
                            saveroot.AppendChild(savedoc.CreateTextNode("\t"));
                            saveroot.AppendChild(import);
                            XmlNode linebreak = savedoc.CreateTextNode("\n\n");
                            saveroot.AppendChild(linebreak);
                            if(!unitmode && globals.NewHeroGroundMode)
                            {
                                saveroot.AppendChild(savedoc.CreateTextNode("\t"));
                                saveroot.AppendChild(company);
                                saveroot.AppendChild(savedoc.CreateTextNode("\n\n"));
                            }
                            break;
                        }
                    }

                    //For best results, disinherit the game object library...

                    //todo for the truly ambitious: IA unit..
                }

                if (unitmode)
                {
                    for (int unitid = 0; unitid < entities.objects.Count; unitid++)
                    {//the most common case is applying this to several abilities within a unit (that is, discount and time), so it would be more efficient to save the abilties together
                        unit unidad = entities.objects[unitid];
                        for (int ableid = 0; ableid < unidad.abilities.Count; ableid++)
                        {
                            ability able = unidad.abilities[ableid];
                            List<string> addunits = new List<string>();
                            for (int i = 0; i < CopyUnits.Count; i++)
                            {
                                for (int j = 0; j < able.applicable_types.Length; j++)
                                {
                                    if (String.Equals(able.applicable_types[j], CopyUnits[i], StringComparison.OrdinalIgnoreCase))
                                    {
                                        if (!CopyUnits.Contains(unidad.unitname)) addunits.Add(CopyUnitNewNames[i]); //Don't make edits
                                    }
                                }
                            }
                            if (addunits.Count > 0)
                            {
                                string[] newtypes = new string[able.applicable_types.Length + addunits.Count];
                                Array.Copy(able.applicable_types, newtypes, able.applicable_types.Length);
                                for (int k = 0; k < addunits.Count; k++)
                                {
                                    newtypes[k + able.applicable_types.Length] = addunits[k];
                                }

                                able.applicable_types = newtypes;
                                unidad.abilities[ableid] = able;
                                entities.objects[unitid] = unidad;

                                XmlDocument doc = new XmlDocument();
                                doc.PreserveWhitespace = true;
                                string modfilepath = getModFile(unidad.datafile, entities);
                                doc.Load(modfilepath);
                                XmlNodeList XMLunits = doc.DocumentElement.SelectNodes("descendant::" + unidad.elementName);
                                foreach (XmlNode XMLunidad in XMLunits)
                                {
                                    if (XMLunidad.Attributes[0].Value == unidad.unitname)
                                    {
                                        XmlNodeList ables = XMLunidad.SelectNodes("descendant::Abilities");
                                        if (ables.Count > 0)
                                        {
                                            XmlNodeList abils = ables[0].SelectNodes("*");
                                            foreach (XmlNode abil in abils)
                                            {
                                                if (abil.Attributes[0].Value == able.name)
                                                {
                                                    WriteXMLTag("Applicable_Unit_Types", SerializeStringArray(able.applicable_types), doc, abil);
                                                    doc.Save(ConvertMainPathToMod(modfilepath));
                                                    break;
                                                }
                                            }
                                        }
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                else
                {
                    //todo create better way to assign heroes
                    //until then, copy spawn sets

                    string corepath = "scripts\\library\\era-spawn-sets";
                    if (!Directory.Exists(corepath)) corepath = "scripts\\library\\eawx-mod-" + entities.modid + "\\spawn-sets";
                    string path = globals.LocalMod + "\\" + corepath;
                    if (!Directory.Exists(path))
                    {
                        try
                        {
                            List<string> spawns = getModFiles(corepath, "*.lua", entities);
                            foreach (string spawn in spawns) File.Copy(spawn, ConvertMainPathToMod(spawn));
                        }
                        catch { };
                    }
                }
                /*var buffer = new StringBuilder();
                var writer = XmlWriter.Create(buffer, new XmlWriterSettings { Indent = true });
                savedoc.Save(writer);
                writer.Close();
                File.WriteAllText(@ConvertMainPathToMod(unitfile, true), buffer.ToString());*/
                savedoc.Save(ConvertMainPathToMod(unitfile));
                if (saveGroundObjs) File.WriteAllLines(ConvertMainPathToMod(groundObjPath), groundObjs);
                if (saveSpaceObjs) File.WriteAllLines(ConvertMainPathToMod(spaceObjPath), spaceObjs);
                if (saveSpaceLibs) File.WriteAllLines(ConvertMainPathToMod(spaceLibPath), spaceLibs);
                SaveText(textfile);
            }
            Thread.CurrentThread.CurrentCulture = globals.UIculture;
            populateAffilUnits();
            AffilListBox.SelectedItem = CopyUnitUsernameTextBox.Text;
            populateAffilUnits();

            MessageBox.Show("Changes saved");
            AffilListBox.SelectedItem = CopyUnitNameTextBox.Text; //Timing is weird and doesn't like being selected before the messagebox
        }

        void AddCopiedUnits(unit unit, string oldname)
        {
            if (entities.spaceUnits.FindIndex(x => x.unitname == oldname) >= 0) entities.spaceUnits.Add(unit);
            else if (entities.groundCompanies.FindIndex(x => x.unitname == oldname) >= 0) entities.groundCompanies.Add(unit);
            else if (entities.groundUnits.FindIndex(x => x.unitname == oldname) >= 0) entities.groundUnits.Add(unit);
            else if (entities.fighters.FindIndex(x => x.unitname == oldname) >= 0) entities.fighters.Add(unit);
            else if (entities.spaceHeroes.FindIndex(x => x.unitname == oldname) >= 0) entities.spaceHeroes.Add(unit);
            else if (entities.heroCompanies.FindIndex(x => x.unitname == oldname) >= 0) entities.heroCompanies.Add(unit);
            else if (entities.groundHeroes.FindIndex(x => x.unitname == oldname) >= 0) entities.groundHeroes.Add(unit);
            else if (entities.structures.FindIndex(x => x.unitname == oldname) >= 0) entities.structures.Add(unit);
            else if (entities.spaceStructures.FindIndex(x => x.unitname == oldname) >= 0) entities.spaceStructures.Add(unit);
            else if (entities.containers.FindIndex(x => x.unitname == oldname) >= 0) entities.containers.Add(unit);
        }

        private void UnitTabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            int save = AffilListBox.SelectedIndex;
            switch (UnitTabControl.SelectedIndex)
            {
                case 0: //Affil
                    UnitRadioButton.Visible = false;
                    SpaceHeroRadioButton.Visible = false;
                    HeroTeamRadioButton.Visible = false;
                    GroundHeroRadioButton.Visible = false;
                    GroundRadioButton.Visible = true;
                    AffilClearButton.Visible = true;
                    AffilListBox.SelectionMode = SelectionMode.MultiExtended;
                    if (UnitRadioButton.Checked || SpaceHeroRadioButton.Checked || HeroTeamRadioButton.Checked || GroundHeroRadioButton.Checked) GroundRadioButton.Checked = true;
                    break;
                case 1: //Stats
                    UnitRadioButton.Visible = true;
                    SpaceHeroRadioButton.Visible = true;
                    HeroTeamRadioButton.Visible = true;
                    GroundHeroRadioButton.Visible = true;
                    GroundRadioButton.Visible = true;
                    AffilClearButton.Visible = false;
                    AffilListBox.SelectionMode = SelectionMode.One;
                    if(save >= 0)
                    {
                        AffilListBox.SelectedItems.Clear();
                        AffilListBox.SelectedIndex = save;
                    }
                    break;
                case 2: //Copy unit
                    UnitRadioButton.Visible = false;
                    SpaceHeroRadioButton.Visible = false;
                    HeroTeamRadioButton.Visible = false;
                    GroundHeroRadioButton.Visible = false;
                    GroundRadioButton.Visible = true;
                    if (UnitRadioButton.Checked) GroundRadioButton.Checked = true;
                    AffilClearButton.Visible = false;
                    AffilListBox.SelectionMode = SelectionMode.One;
                    if (save >= 0)
                    {
                        AffilListBox.SelectedItems.Clear();
                        AffilListBox.SelectedIndex = save;
                    }
                    break;
                case 3: //Create hero
                    UnitRadioButton.Visible = true;
                    SpaceHeroRadioButton.Visible = true;
                    HeroTeamRadioButton.Visible = false;
                    GroundHeroRadioButton.Visible = true;
                    GroundRadioButton.Visible = false;
                    if (HeroTeamRadioButton.Checked) SpaceRadioButton.Checked = true;
                    if (GroundRadioButton.Checked) SpaceRadioButton.Checked = true;
                    AffilClearButton.Visible = false;
                    AffilListBox.SelectionMode = SelectionMode.One;
                    if (save >= 0)
                    {
                        AffilListBox.SelectedItems.Clear();
                        AffilListBox.SelectedIndex = save;
                    }
                    break;
                    //default:
                    // code block
                    //break;
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            string newmod = RemoveIllegalFinenameChars(NewModTextBox.Text);

            if (newmod == "")
            {
                MessageBox.Show("A mod name must be entered.");
                NewModTextBox.Select();
                return;
            }

            if (Directory.Exists(globals.localmodpath + "\\" + newmod))
            {
                MessageBox.Show("A mod of that name already exists");
                ModListBox.SelectedItem = newmod;
                return;
            }

            globals.LocalMod = globals.localmodpath + "\\" + newmod;
            System.IO.Directory.CreateDirectory(globals.LocalMod);
            File.WriteAllText(globals.LocalMod + "\\Tilotny", LastFolderOrFile(UpOneFolder(globals.modpaths[0])));
            List<string> files = getModFiles("Text", "*.txt", entities);

            CopyMainToMod(getNonSubModFile("Text\\MasterTextFile_ENGLISH.dat"));
            //CopyMainToMod(getModFile("Text\\datassembler.exe", entities)); //todo kiilit and use dat functions directly
            //System.Diagnostics.Process.Start("\"" + globals.LocalMod + "\\Data\\Text\\datassembler.exe\"", "/e \"" + globals.LocalMod + "\\Data\\Text\\MasterTextFile_ENGLISH.dat\" \"" + globals.LocalMod + "\\Data\\Text\\MasterTextFile_ENGLISH.txt\"");
            CopyMainToMod(getNonSubModFile("Text\\Submod_text.txt"));

            ModListBox.Items.Add(newmod);
            ModListBox.SelectedItem = newmod;
        }

        string getNonSubModFile(string corepath)
        {
            try
            {
                string corenne = "";
                foreach (string modpath in globals.modpaths)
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

        private void DeleteButton_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show("Are you sure you want to delete " + globals.LocalModName + "?", "Delete Submod", MessageBoxButtons.YesNoCancel) == DialogResult.Yes) //Creates the yes function
            {
                Directory.Delete(UpOneFolder(globals.LocalMod), true);
                ModListBox.Items.Remove(globals.LocalModName);
            }
        }

        private void CopyModButton_Click(object sender, EventArgs e)
        {
            if (ModListBox.SelectedItems.Count == 0)
            {
                MessageBox.Show("A source mod mut be selected.");
                ModListBox.Select();
                return;
            }

            string newmod = RemoveIllegalFinenameChars(NewModTextBox.Text);

            if (newmod == "")
            {
                MessageBox.Show("A mod name must be entered.");
                NewModTextBox.Select();
                return;
            }

            if (ModListBox.Items.Contains(newmod))
            {
                MessageBox.Show("A mod of that name already exists");
                ModListBox.SelectedItem = newmod;
                return;
            }

            //copying folders recursively is apparently quite hard
            string[] modfiles = Directory.GetFiles(globals.localmodpath + "\\" + ModListBox.SelectedItem.ToString(), "*.*", SearchOption.AllDirectories);
            foreach (string modfile in modfiles)
            {
                string newfile = modfile.Replace(globals.localmodpath + "\\" + ModListBox.SelectedItem.ToString(), globals.localmodpath + "\\" + newmod);
                Directory.CreateDirectory(UpOneFolder(newfile));
                File.Copy(modfile, newfile);
            }

            ModListBox.Items.Add(newmod);
            ModListBox.SelectedItem = newmod;
        }

        private void setModUnselected()
        {
            ModNameLabel.Text = "Active Submod: None";
            LaunchOptionsIndicator.Text = "";
            globals.LocalMod = "";
            globals.LocalModName = "";
            tabHidePanel.Visible = true;
            LaunchModButton.Enabled = false;
            ModFilesButton.Enabled = false;
            CopyModButton.Enabled = false;
        }

        private void ModListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (ModListBox.SelectedItem != null)
            {
                setLocalMod(ModListBox.SelectedItem.ToString());
                CopyModButton.Enabled = true;
            }
            else
            {
                setModUnselected();
            }
            globals.unitsloaded = false;
        }

        private void setLocalMod(string mod)
        {
            ModNameLabel.Text = "Active Mod: " + mod;
            LaunchOptionsIndicator.Text = "Modpath=Mods\\" + mod;
            foreach(string modpath in globals.modpaths)
            {
                if(modpath.Contains("content\\32470\\")) LaunchOptionsIndicator.Text += " STEAMMOD=" + LastFolderOrFile(UpOneFolder(modpath));
                else LaunchOptionsIndicator.Text += " Modpath=Mods\\" + LastFolderOrFile(UpOneFolder(modpath));
            }
                //" STEAMMOD=" + globals.SourceModName; //todo replace with entities.modpaths

            globals.LocalMod = globals.localmodpath +"\\" + mod + "\\Data";
            globals.LocalModName = mod;

            tabHidePanel.Visible = false;
            LaunchModButton.Enabled = true;
            ModFilesButton.Enabled = true;

            entities.modpaths.Clear();
            //Todo full custom mod stacks properly
            entities.modpaths.Add(globals.LocalMod);
            foreach(string modpath in globals.modpaths) entities.modpaths.Add(modpath);
        }

        private void CopyMainToMod(string MainPath)
        {
            File.Copy(MainPath, ConvertMainPathToMod(MainPath, false, true));
        }

        private void ReadFactionData()
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            this.BeginInvoke(new Action(() => this.Enabled = false));
            while (FactionPanel.Controls.Count > 0)
            {
                foreach (Control tokill in FactionPanel.Controls)
                {
                    FactionPanel.Controls.Remove(tokill);
                }
            }
            //if (entities.Text.Count <= 0)
            //{
                entities.Text = DatParser.ReadDat(getModFile("Text\\MasterTextFile_ENGLISH.dat", entities), ',', 0);
                crcGlobals.initTable();
            //}
            XmlDocument doc = new XmlDocument();
            doc.PreserveWhitespace = true;
            doc.Load(getModFile("XML\\Factions.xml", entities));
            XmlNode root = doc.DocumentElement;
            XmlNode cap = root.SelectSingleNode("descendant::Faction").SelectSingleNode("descendant::Space_Tactical_Unit_Cap");
            PopulationBox.Value = Convert.ToInt32(cap.LastChild.Value);
            var factions = root.SelectNodes("descendant::Faction");
            string[] gameconstants = File.ReadAllLines(getModFile("Scripts\\Library"+globals.ContentLoaderPath+ "\\GameConstants.lua", entities));
            int factionnamestart = 0;
            for (int i = 0; i < gameconstants.Length; i++)
            {
                if (gameconstants[i].Contains("ALL_FACTION_NAMES"))
                {
                    factionnamestart = i + 1;
                    break;
                }
            }
            int factionCount = -1;
            foreach (XmlElement faction in factions)
            {
                string name = faction.GetAttribute("Name");
                string id = faction.SelectSingleNode("descendant::Text_ID").InnerText.Trim();
                string color = faction.SelectSingleNode("descendant::Color").InnerText.Trim();
                string taccolor = faction.SelectSingleNode("descendant::No_Colorization_Color").InnerText.Trim();
                factionCount += 1;
                int[] col = ReadXMLCSV(color);
                int[] tcol = ReadXMLCSV(taccolor);

                string LuaName = name.ToUpper() + " = ";
                bool found = false;
                for (int i = factionnamestart; i < factionnamestart + 100; i++)
                {
                    string visible = gameconstants[i];
                    if (visible.Contains(LuaName))
                    {
                        LuaName = visible.Substring(visible.IndexOf("\"")+1, visible.LastIndexOf("\"") - visible.IndexOf("\"") - 1);
                        if (LuaName == "REPORT_THIS_PROTEUS_BUG_B") //Probably best to hide this, but it's always going to be a bit weird when it shares an ID with nonplayable
                        {
                            LuaName = "Minor Warlords";
                        }
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    LuaName = "";
                }

                int basey = 55 * factionCount;
                int secondy = basey + 24;

                var label = new Label();
                label.Location = new Point(10, basey);
                label.Text = name;
                label.Tag = name;
                FactionPanel.Controls.Add(label);

                var namelabel = new Label();
                namelabel.Location = new Point(10, secondy);
                namelabel.Text = "Name:";
                namelabel.Width = 40;
                FactionPanel.Controls.Add(namelabel);

                var namebox = new TextBox();
                namebox.Location = new Point(50, secondy);
                namebox.Tag = name;
                namebox.Width = 150;
                namebox.Text = LuaName;
                FactionPanel.Controls.Add(namebox);

                int dropwidth = 40;

                var colorlabel = new Button();
                colorlabel.Location = new Point(220, basey);
                colorlabel.Tag = name;
                colorlabel.Text = "Faction Color RGB Alpha...";
                colorlabel.BackColor = Color.FromArgb(255, col[0], col[1], col[2]);
                colorlabel.Width = 370 + dropwidth - 220;
                colorlabel.Name = "MC_" + factionCount.ToString();
                colorlabel.Click += new EventHandler(this.ColorButton_Click);
                FactionPanel.Controls.Add(colorlabel);

                var rcolor = new NumericUpDown();
                rcolor.Location = new Point(220, secondy);
                rcolor.Tag = name;
                rcolor.Maximum = 255;
                rcolor.Value = col[0];
                rcolor.Width = dropwidth;
                rcolor.Name = "CR_" + factionCount.ToString();
                rcolor.ValueChanged += new EventHandler(this.NumericColor_Set);
                FactionPanel.Controls.Add(rcolor);

                var gcolor = new NumericUpDown();
                gcolor.Location = new Point(270, secondy);
                gcolor.Tag = name;
                gcolor.Maximum = 255;
                gcolor.Value = col[1];
                gcolor.Width = dropwidth;
                gcolor.Name = "CG_" + factionCount.ToString();
                gcolor.ValueChanged += new EventHandler(this.NumericColor_Set);
                FactionPanel.Controls.Add(gcolor);

                var bcolor = new NumericUpDown();
                bcolor.Location = new Point(320, secondy);
                bcolor.Tag = name;
                bcolor.Maximum = 255;
                bcolor.Value = col[2];
                bcolor.Width = dropwidth;
                bcolor.Name = "CB_" + factionCount.ToString();
                bcolor.ValueChanged += new EventHandler(this.NumericColor_Set);
                FactionPanel.Controls.Add(bcolor);

                var acolor = new NumericUpDown();
                acolor.Location = new Point(370, secondy);
                acolor.Tag = name;
                acolor.Maximum = 255;
                acolor.Value = col[3];
                acolor.Width = dropwidth;
                acolor.Name = "CA_" + factionCount.ToString();
                FactionPanel.Controls.Add(acolor);

                var tcolorlabel = new Button();
                tcolorlabel.Location = new Point(500, basey);
                tcolorlabel.Tag = name;
                tcolorlabel.Text = "Tactical Unit Color RGB Alpha...";
                tcolorlabel.BackColor = Color.FromArgb(255, tcol[0], tcol[1], tcol[2]);
                tcolorlabel.Width = 650 + dropwidth - 500; ;
                tcolorlabel.Name = "TC_" + factionCount.ToString();
                tcolorlabel.Click += new EventHandler(this.tColorButton_Click);
                FactionPanel.Controls.Add(tcolorlabel);

                var rtcolor = new NumericUpDown();
                rtcolor.Location = new Point(500, secondy);
                rtcolor.Tag = name;
                rtcolor.Maximum = 255;
                rtcolor.Value = tcol[0];
                rtcolor.Width = dropwidth;
                rtcolor.Name = "TR_" + factionCount.ToString();
                rtcolor.ValueChanged += new EventHandler(this.NumerictColor_Set);
                FactionPanel.Controls.Add(rtcolor);

                var gtcolor = new NumericUpDown();
                gtcolor.Location = new Point(550, secondy);
                gtcolor.Tag = name;
                gtcolor.Maximum = 255;
                gtcolor.Value = tcol[1];
                gtcolor.Width = dropwidth;
                gtcolor.Name = "TG_" + factionCount.ToString();
                gtcolor.ValueChanged += new EventHandler(this.NumerictColor_Set);
                FactionPanel.Controls.Add(gtcolor);

                var btcolor = new NumericUpDown();
                btcolor.Location = new Point(600, secondy);
                btcolor.Tag = name;
                btcolor.Maximum = 255;
                btcolor.Value = tcol[2];
                btcolor.Width = dropwidth;
                btcolor.Name = "TB_" + factionCount.ToString();
                btcolor.ValueChanged += new EventHandler(this.NumerictColor_Set);
                FactionPanel.Controls.Add(btcolor);

                var atcolor = new NumericUpDown();
                atcolor.Location = new Point(650, secondy);
                atcolor.Tag = name;
                atcolor.Maximum = 255;
                atcolor.Value = tcol[3];
                atcolor.Width = dropwidth;
                atcolor.Name = "TA_" + factionCount.ToString();
                FactionPanel.Controls.Add(atcolor);

                var transparent = new Button();
                transparent.Location = new Point(700, secondy);
                transparent.Tag = name;
                transparent.Text = "Set Transparent";
                transparent.Width = 120;
                transparent.Click += new EventHandler(this.TransparentModButton_Click);
                FactionPanel.Controls.Add(transparent);

                var copy = new Button();
                copy.Location = new Point(700, basey);
                copy.Tag = name;
                copy.Text = "Copy main color";
                copy.Width = 120;
                copy.Click += new EventHandler(this.CopyColorButton_Click);
                FactionPanel.Controls.Add(copy);

                doc = new XmlDocument();
                doc.PreserveWhitespace = true;
                doc.Load(getModFile("XML\\GameConstants.xml", entities));
                root = doc.DocumentElement;
                string predict = root.SelectSingleNode("descendant::ShouldDisplayPredictionPaths").InnerText.Trim();
                if (predict.ToUpper().Contains("TRUE")) PathfindCheckBox.Checked = true;
            }

            this.BeginInvoke(new Action(() => this.Enabled = true));
            Thread.CurrentThread.CurrentCulture = globals.UIculture;
        }

        private void SaveFactionButton_Click(object sender, EventArgs e)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            XmlDocument doc = new XmlDocument();
            doc.PreserveWhitespace = true;
            doc.Load(getModFile("XML\\GameConstants.xml", entities));
            XmlNode constroot = doc.DocumentElement;
            string good = constroot.SelectSingleNode("descendant::Good_Side_Name").InnerText.Trim();
            string evil = constroot.SelectSingleNode("descendant::Evil_Side_Name").InnerText.Trim();
            string corrupt = constroot.SelectSingleNode("descendant::Corrupt_Side_Name").InnerText.Trim();
            XmlNode pathfind = constroot.SelectSingleNode("descendant::ShouldDisplayPredictionPaths");
            if (PathfindCheckBox.Checked) pathfind.InnerText = "true";
            else pathfind.InnerText = "false";
            string dest = globals.LocalMod + "\\XML\\GameConstants.xml";
            System.IO.Directory.CreateDirectory(UpOneFolder(dest));
            doc.PreserveWhitespace = true;
            doc.Save(dest);

            XmlDocument trades = new XmlDocument();
            trades.PreserveWhitespace = true;
            trades.Load(getModFile("XML\\TradeRouteLines.xml", entities));
            XmlNode traderoot = trades.DocumentElement.SelectSingleNode("descendant::TradeRouteLine");
            XmlNodeList traderoutes = traderoot.SelectNodes("descendant::Settings_For_Faction");

            doc = new XmlDocument();
            doc.PreserveWhitespace = true;
            doc.Load(getModFile("XML\\Factions.xml", entities));
            XmlNode root = doc.DocumentElement;
            XmlNodeList factions = root.SelectNodes("descendant::Faction");

            string constantsPath = getModFile("Scripts\\Library" + globals.ContentLoaderPath + "\\GameConstants.lua", entities);
            string[] gameconstants = File.ReadAllLines(getModFile(constantsPath, entities));
            int factionnamestart = 0;
            int factioncolorstart = 0;
            string[] textfile = LoadText();

            for (int i = 0; i < gameconstants.Length; i++)
            {
                if (gameconstants[i].Contains("FACTION_COLORS"))
                {
                    factioncolorstart = i + 1;
                }
                if (gameconstants[i].Contains("ALL_FACTION_NAMES"))
                {
                    factionnamestart = i + 1;
                }
                if (factioncolorstart > 0 && factionnamestart > 0) break;
            }

            foreach (XmlElement faction in factions)
            {
                string name = faction.GetAttribute("Name");
                int[] argbs = new int[8];
                string newStringID = "";
                foreach (NumericUpDown control in FactionPanel.Controls.OfType<NumericUpDown>())
                {
                    if (name == (String)control.Tag)
                    {
                        if (control.Name.Contains("CR")) argbs[0] = (int)control.Value;
                        else if(control.Name.Contains("CG")) argbs[1] = (int)control.Value;
                        else if (control.Name.Contains("CB")) argbs[2] = (int)control.Value;
                        else if (control.Name.Contains("CA")) argbs[3] = (int)control.Value;
                        else if (control.Name.Contains("TR")) argbs[4] = (int)control.Value;
                        else if (control.Name.Contains("TG")) argbs[5] = (int)control.Value;
                        else if (control.Name.Contains("TB")) argbs[6] = (int)control.Value;
                        else if (control.Name.Contains("TA")) argbs[7] = (int)control.Value;
                    }
                }
                foreach (TextBox control in FactionPanel.Controls.OfType<TextBox>())
                {
                    if (name == (String)control.Tag)
                    {
                        newStringID = control.Text;
                    }
                }
                if (name != "Imperial_Proteus")
                {
                    XmlNode text = faction.SelectSingleNode("descendant::Text_ID"); //FotR Underworld is the main offender, but it is theoretically possible any faction doesn't have one
                    if (text.LastChild != null)
                    {
                        string Text_ID = text.LastChild.Value.Trim();
                        textfile = SetTextID(textfile, Text_ID, newStringID);
                    }
                }

                XmlNode pop = faction.SelectSingleNode("descendant::Space_Tactical_Unit_Cap");
                pop.LastChild.Value = PopulationBox.Value.ToString();

                string Mcolor = argbs[0].ToString() + ", " + argbs[1].ToString() + ", " + argbs[2].ToString() + ", " + argbs[3].ToString();
                XmlNode color = faction.SelectSingleNode("descendant::Color");
                color.LastChild.Value = Mcolor;
                XmlNode dcolor = faction.SelectSingleNode("descendant::Display_Font_Color");
                dcolor.LastChild.Value = Mcolor;
                XmlNode rcolor = faction.SelectSingleNode("descendant::Space_Retreat_Countdown_Color_RGBA");
                if (rcolor != null) rcolor.LastChild.Value = Mcolor; //Unplayables don't have every field
                XmlNode lcolor = faction.SelectSingleNode("descendant::Land_Retreat_Countdown_Color_RGBA");
                if (lcolor != null) lcolor.LastChild.Value = Mcolor;
                XmlNode scolor = faction.SelectSingleNode("descendant::Selection_Blob_RGBA");
                if (scolor != null) scolor.LastChild.Value = Mcolor;

                if(name.ToUpper() == good)
                {
                    foreach (XmlNode route in traderoutes)
                    {
                        string routename = faction.GetAttribute("Good");
                        if (routename == name)
                        {
                            XmlNode ZOcolor = route.SelectSingleNode("descendant::Color_Zoomed_Out");
                            if (!ZOcolor.InnerText.Contains("150, 150, 150, 255"))
                            {
                                ZOcolor.InnerText = Mcolor;
                                XmlNode ZIcolor =  route.SelectSingleNode("descendant::Color_Zoomed_In");
                                ZIcolor.InnerText = Mcolor;
                            }
                        }
                    }
                }

                if (name.ToUpper() == evil)
                {
                    foreach (XmlNode route in traderoutes)
                    {
                        string routename = faction.GetAttribute("Evil");
                        if (routename == name)
                        {
                            XmlNode ZOcolor = route.SelectSingleNode("descendant::Color_Zoomed_Out");
                            if (!ZOcolor.InnerText.Contains("150, 150, 150, 255"))
                            {
                                ZOcolor.InnerText = Mcolor;
                                XmlNode ZIcolor = route.SelectSingleNode("descendant::Color_Zoomed_In");
                                ZIcolor.InnerText = Mcolor;
                            }
                        }
                    }
                }

                if (name.ToUpper() == corrupt)
                {
                    foreach (XmlNode route in traderoutes)
                    {
                        string routename = faction.GetAttribute("Corrupt");
                        if (routename == name)
                        {
                            XmlNode ZOcolor = route.SelectSingleNode("descendant::Color_Zoomed_Out");
                            if (!ZOcolor.InnerText.Contains("150, 150, 150, 255"))
                            {
                                ZOcolor.InnerText = Mcolor;
                                XmlNode ZIcolor = route.SelectSingleNode("descendant::Color_Zoomed_In");
                                ZIcolor.InnerText = Mcolor;
                            }
                        }
                    }
                }

                XmlNode tcolor = faction.SelectSingleNode("descendant::No_Colorization_Color");
                tcolor.LastChild.Value = argbs[4].ToString() + ", " + argbs[5].ToString() + ", " + argbs[6].ToString() + ", " + argbs[7].ToString();

                string LuaName = "[\"" + name.ToUpper() + "\"]";
                for (int i = factioncolorstart; i < factioncolorstart + 100; i++)
                {
                    string visible = gameconstants[i];
                    if (visible.Contains(LuaName))
                    {
                        gameconstants[i] = "        " + LuaName + " = {r = "+ argbs[0].ToString() + ", g = "+ argbs[1].ToString() + ", b = "+ argbs[2].ToString() + "},";
                        break;
                    }
                }
                LuaName = name.ToUpper() + " = ";
                for (int i = factionnamestart; i < factionnamestart + 100; i++)
                {
                    string visible = gameconstants[i];
                    if (visible.Contains(LuaName))
                    {
                        gameconstants[i] = "        "+LuaName + "\"" + newStringID + "\",";
                        if (name == "Imperial_Proteus")
                        {
                            gameconstants[i] = "        IMPERIAL_PROTEUS = \"REPORT_THIS_PROTEUS_BUG_B\",";
                        }
                        break;
                    }
                }
            }
            SaveText(textfile);

            dest = globals.LocalMod + "\\XML\\Factions.xml";
            doc.Save(dest);
            dest = globals.LocalMod + "\\XML\\TradeRouteLines.xml";
            trades.Save(dest);

            File.WriteAllLines(ConvertMainPathToMod(constantsPath),gameconstants);
            MessageBox.Show("Changes saved");
            Thread.CurrentThread.CurrentCulture = globals.UIculture;
        }

        private void LaunchModButton_Click(object sender, EventArgs e)
        {
            System.Diagnostics.Process.Start(globals.localmodpath + "\\..\\StarWarsG.exe", LaunchOptionsIndicator.Text);
        }

        private void ModFilesButton_Click(object sender, EventArgs e)
        {
            System.Diagnostics.Process.Start(UpOneFolder(globals.LocalMod));
        }

        private void tabControl1_SelectedIndexChanged(object sender, EventArgs e)
        {
            switch (tabControl1.SelectedIndex)
            {
                case 1:
                    ReadFactionData();
                    break;
                case 2:
                    loadAffilData();
                    SpaceRadioButton.Checked = false; //force a reload of the armor types when it is turned on later in the process
                    break;
                //default:
                    // code block
                    //break;
            }
        }

        private void ColorButton_Click(object sender, EventArgs e)
        {
            ColorDialog colorDialog1 = new ColorDialog();
            if (colorDialog1.ShowDialog() == DialogResult.OK)
            {
                foreach (NumericUpDown control in FactionPanel.Controls.OfType<NumericUpDown>())
                {
                    if (((Control)sender).Tag == control.Tag)
                    {
                        if (control.Name.Contains("C"))
                        {
                            if (control.Name.Contains("R")) control.Value = colorDialog1.Color.R;
                            else if (control.Name.Contains("G")) control.Value = colorDialog1.Color.G;
                            else if (control.Name.Contains("B")) control.Value = colorDialog1.Color.B;
                            //else if (control.Name.Contains("A")) Can't set A from dialog
                        }
                    }
                }
            }
        }

        private void tColorButton_Click(object sender, EventArgs e)
        {
            ColorDialog colorDialog1 = new ColorDialog();
            if (colorDialog1.ShowDialog() == DialogResult.OK)
            {
                foreach (NumericUpDown control in FactionPanel.Controls.OfType<NumericUpDown>())
                {
                    if (((Control)sender).Tag == control.Tag)
                    {

                        if (control.Name.Contains("T"))
                        {
                            if (control.Name.Contains("R")) control.Value = colorDialog1.Color.R;
                            else if (control.Name.Contains("G")) control.Value = colorDialog1.Color.G;
                            else if (control.Name.Contains("B")) control.Value = colorDialog1.Color.B;
                        }
                    }
                }
            }
        }

        private void TransparentModButton_Click(object sender, EventArgs e)
        {
            foreach (NumericUpDown control in FactionPanel.Controls.OfType<NumericUpDown>())
            {
                if (((Control)sender).Tag == control.Tag)
                {
                    if (control.Name.Contains("T")) control.Value = 255;
                }
            }
        }

        private void NumericColor_Set(object sender, EventArgs e)
        {
            foreach (Button control in FactionPanel.Controls.OfType<Button>())
            {
                if (((Control)sender).Tag == control.Tag)
                {
                    if (control.Name.Contains("MC"))
                    {
                        if (((NumericUpDown)sender).Name.Contains("R"))
                        {
                            control.BackColor = Color.FromArgb(255,(int)((NumericUpDown)sender).Value, control.BackColor.G, control.BackColor.B);
                        }
                        else if (((NumericUpDown)sender).Name.Contains("G"))
                        {
                            control.BackColor = Color.FromArgb(255, control.BackColor.R, (int)((NumericUpDown)sender).Value, control.BackColor.B);
                        }
                        else if (((NumericUpDown)sender).Name.Contains("B"))
                        {
                            control.BackColor = Color.FromArgb(255, control.BackColor.R, control.BackColor.G, (int)((NumericUpDown)sender).Value);
                        }
                    }
                }
            }
        }

        private void NumerictColor_Set(object sender, EventArgs e)
        {
            foreach (Button control in FactionPanel.Controls.OfType<Button>())
            {
                if (((Control)sender).Tag == control.Tag)
                {
                    if (control.Name.Contains("TC"))
                    {
                        if (((NumericUpDown)sender).Name.Contains("R"))
                        {
                            control.BackColor = Color.FromArgb(255, (int)((NumericUpDown)sender).Value, control.BackColor.G, control.BackColor.B);
                        }
                        else if (((NumericUpDown)sender).Name.Contains("G"))
                        {
                            control.BackColor = Color.FromArgb(255, control.BackColor.R, (int)((NumericUpDown)sender).Value, control.BackColor.B);
                        }
                        else if (((NumericUpDown)sender).Name.Contains("B"))
                        {
                            control.BackColor = Color.FromArgb(255, control.BackColor.R, control.BackColor.G, (int)((NumericUpDown)sender).Value);
                        }
                    }
                }
            }
        }

        private void CopyColorButton_Click(object sender, EventArgs e)
        {
            decimal[] color = new decimal[4];

            foreach (NumericUpDown control in FactionPanel.Controls.OfType<NumericUpDown>())
            {
                if (((Control)sender).Tag == control.Tag)
                {
                    if (control.Name.Contains("C"))
                    {
                        if (control.Name.Contains("R")) color[0] = control.Value;
                        else if (control.Name.Contains("G")) color[1] = control.Value;
                        else if (control.Name.Contains("B")) color[2] = control.Value;
                        else if (control.Name.Contains("A")) color[3] = control.Value;
                    }
                }
            }

            foreach (NumericUpDown control in FactionPanel.Controls.OfType<NumericUpDown>())
            {
                if (((Control)sender).Tag == control.Tag)
                {
                    if (control.Name.Contains("T"))
                    {
                        if (control.Name.Contains("R")) control.Value = color[0];
                        else if (control.Name.Contains("G")) control.Value = color[1];
                        else if (control.Name.Contains("B")) control.Value = color[2];
                        else if (control.Name.Contains("A")) control.Value = color[3];
                    }
                }
            }
        }

        private void VersionComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            //Set mod specific settings like factory behaviors/specail factories here
            //May include legacy versions of mods for backend changes, custom config files if people need them. To be enabled instead of autohandled then
            //Once mod contentloader is removed, add 3.5 Legacy version
            globals.ContentLoaderPath = "";
            if ((String)VersionComboBox.SelectedItem == "Thrawn's Revenge")
            {
                if (entities.version <= 35) globals.ContentLoaderPath = "\\eawx-mod-icw";
                algorithm_data.level2crew = 100;
                algorithm_data.level2shield = 1700;
                algorithm_data.level3crew = -1;
                algorithm_data.level3shield = -1;
                algorithm_data.level4crew = -1;
                algorithm_data.level4shield = -1;
            }
            else if ((String)VersionComboBox.SelectedItem == "Fall of the Republic")
            {
                if (entities.version <= 35) globals.ContentLoaderPath = "\\eawx-mod-fotr";
                algorithm_data.level2crew = 70;
                algorithm_data.level2shield = -1;
                algorithm_data.level3crew = 190;
                algorithm_data.level3shield = 3500;
                algorithm_data.level4crew = 480;
                algorithm_data.level4shield = -1;
            }
            else if ((String)VersionComboBox.SelectedItem == "Revan's Revenge")
            {
                if (entities.version <= 35) globals.ContentLoaderPath = "\\eawx-mod-rev";
                algorithm_data.level2crew = 30;
                algorithm_data.level2shield = -1;
                algorithm_data.level3crew = 100;
                algorithm_data.level3shield = 1600;
                algorithm_data.level4crew = 300;
                algorithm_data.level4shield = -1;
            }

            SetAffilMods();
        }

        private void SetAffilMods()
        {
            if (entities.modid == "icw")
            {
                for (int i = 0; i < globals.playablefactions.Count; i++)
                {
                    playablefaction faction = globals.playablefactions[i];
                    if (faction.factionname == "Hapes_Consortium")
                    {
                        faction.parallelshipyards = true;
                    }
                    else if (faction.factionname == "Zsinj_Empire")
                    {
                        faction.altshipyard = "Pirate_Base";
                        faction.level42shipyard = "Rancor_Base";
                        faction.shipyards.Add("Rancor_Base");
                        faction.shipyards.Add("Pirate_Base");
                        if(entities.version > 35)
                        {
                            faction.altshipyard2 = "Super_Pirate_Base";
                            faction.shipyards.Add("Super_Pirate_Base");
                        }
                    }
                    else if (faction.factionname == "Corporate_Sector")
                    {
                        faction.altshipyard = "CSA_Ship_Market";
                        faction.shipyards.Add("CSA_Ship_Market");
                    }
                    else if (faction.factionname == "Hutt_Cartels")
                    {
                        faction.altshipyard = "Pirate_Base";
                        faction.shipyards.Add("Pirate_Base");
                        if (entities.version > 35)
                        {
                            faction.altshipyard2 = "Super_Pirate_Base";
                            faction.shipyards.Add("Super_Pirate_Base");
                        }
                    }
                    /*else if (faction.factionname == "Rebel")
                    {
                        faction.altshipyard = "Pirate_Base";
                    }*/

                    globals.playablefactions[i] = faction;
                }
            }
            else if (entities.modid == "fotr")
            {
                for (int i = 0; i < globals.playablefactions.Count; i++)
                {
                    playablefaction faction = globals.playablefactions[i];
                    if (faction.factionname == "Rebel")
                    {
                        faction.altshipyard = "Sabaoth_HQ";
                        faction.shipyards.Add("Sabaoth_HQ");
                        faction.specialfactories.Add("R_Ground_Light_Vehicle_Factory");
                        faction.specialfactorydefers.Add("R_Ground_Heavy_Vehicle_Factory");
                    }
                    else if (faction.factionname == "Empire")
                    {
                        faction.factories.Remove("Jedi_Ground_Barracks"); //Treat as a corporation rather than factory
                        faction.shipyards.Add("Republic_Naval_Command_Centre");
                    }
                    else if (faction.factionname == "Sector_Forces")
                    {
                        faction.factories.Remove("Jedi_Ground_Barracks");
                        faction.factories.Remove("E_Ground_Barracks"); //SF has both, but for my purposes I want to only use SF_
                    }
                    else if (faction.factionname == "Hutt_Cartels")
                    {
                        faction.altshipyard = "Pirate_Base";
                        faction.shipyards.Add("Pirate_Base");
                    }

                    globals.playablefactions[i] = faction;
                }
            }
            else if (entities.modid == "rev")
            {
                for (int i = 0; i < globals.playablefactions.Count; i++)
                {
                    playablefaction faction = globals.playablefactions[i];
                    if (faction.factionname == "Rebel")
                    {
                        faction.level42shipyard = "Star_Forge_Relay";
                        faction.shipyards.Add("Star_Forge_Relay");
                        faction.specialfactories.Add("R_Ground_Light_Vehicle_Factory");
                        faction.specialfactories.Add("R_Ground_Advanced_Vehicle_Factory");
                        faction.specialfactorydefers.Add("R_Ground_Heavy_Vehicle_Factory");
                        faction.specialfactorydefers.Add("R_Ground_Heavy_Vehicle_Factory");
                    }
                    /*else if (faction.factionname == "Hutt_Cartels")
                    {
                        faction.altshipyard = "Pirate_Base";
                    }*/

                    globals.playablefactions[i] = faction;
                }
            }
            //else todo IR

            globals.allfactories = new List<string>();
            foreach (playablefaction faction in globals.playablefactions)
            {
                foreach (string factory in faction.factories)
                {
                    if (!globals.allfactories.Contains(factory))
                    {
                        globals.allfactories.Add(factory);
                    }
                }
                foreach (string shipyard in faction.shipyards)
                {
                    if (!globals.allfactories.Contains(shipyard))
                    {
                        globals.allfactories.Add(shipyard);
                    }
                }
                if (faction.level42shipyard != "" && !globals.allfactories.Contains(faction.level42shipyard))
                {
                    globals.allfactories.Add(faction.level42shipyard);
                }
                if (faction.altshipyard != "" && !globals.allfactories.Contains(faction.altshipyard))
                {
                    globals.allfactories.Add(faction.altshipyard);
                }
                if (faction.altshipyard2 != "" && !globals.allfactories.Contains(faction.altshipyard2))
                {
                    globals.allfactories.Add(faction.altshipyard2);
                }
            }
        }

        private void FilterComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (SpaceRadioButton.Checked)
            {
                foreach (ListBox control in UnitAffilPanel.Controls.OfType<ListBox>())
                {
                    control.SelectedItems.Clear();
                    for (int i = FilterComboBox.SelectedIndex; i < 4; i++)
                    {
                        control.SelectedItems.Add(control.Items[i]);
                    }
                }
            }
        }

        private void ModStackButton_Click(object sender, EventArgs e)
        {
            SubmodSetup subs = new SubmodSetup();
            subs.localmodpath = globals.localmodpath;
            subs.steammodpath = globals.steammodpath;
            subs.ShowDialog();

            if (subs.reload)
            {
                globals.modpaths = subs.Args;
                tabControl1.SelectedIndex = 0;
                populateModPage();
                setModUnselected();
                if (subs.devmode) devModeOn();
            }
        }

        private void ShowAllModsCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            populateModPage();
        }

        private void ApplyCalcButton_Click(object sender, EventArgs e)
        {
            CPBox.Value = CPCalcBox.Value;
            if(PopCalcBox.Visible) PopBox.Value = PopCalcBox.Value;
            if (BuildTimeCalcBox.Visible) BuildTimeBox.Value = BuildTimeCalcBox.Value;
            if (CostCalcBox.Visible) CostBox.Value = CostCalcBox.Value;
            if (MaintenanceCalcBox.Visible) MaintenanceBox.Value = MaintenanceCalcBox.Value;
            if (BountyCalcBox.Visible) BountyBox.Value = BountyCalcBox.Value;
        }

        private void RecalcCPHook(object sender, EventArgs e)
        {
            if(!(AffilListBox.Tag is null))
            {
                unit unit = (unit)AffilListBox.Tag;
                float defensemod = getDefenseMod(unit);
                float avgdps = 0;
                float avgdpsA = 0;
                foreach (hardpoint hp in unit.consolidatedhps)
                {
                    if (hp.damageAmount > 0)
                    {
                        WeaponMods weap = GetWeaponMods(hp.damageType);
                        float dps = hpDPS(hp);
                        avgdps += dps * weap.median;
                        avgdpsA += dps * weap.medianA;
                    }
                }
                //if (entities.version > 35) avgdpsA = avgdps; TODO once fixed, stop used bugged armor only calc except for legacy versions

                float healscore = 0;
                ability healable = unit.abilities.FirstOrDefault(s => s.type == "Force_Healing_Ability"); //todo may need to find last instead
                if (healable.recharge > 0)
                {
                    healscore = getHealScore(healable);
                }

                if (SpaceRadioButton.Checked || SpaceHeroRadioButton.Checked)
                {
                    defensemod = 1; //todo delete this line once 3.5 and up do use it
                    if (entities.version <= 35) defensemod = 1;
                    double calcCP = CalculateSpaceCP(avgdps, (float)AccTierBox.Value, healscore, (float)hpBox.Value, ATypeComboBox.Text, (float)ShieldBox.Value, STypeComboBox.Text, (float)RegenBox.Value, defensemod, entities);
                    CPCalcBox.Value = (decimal)calcCP;
                    calcCP += getComplementCP(unit, entities, true);
                    PopCalcBox.Value = (decimal)CalculateSpacePop(calcCP, 20000); //todo read length
                    CostCalcBox.Value = (decimal)CalculateSpaceCost(calcCP);
                    BuildTimeCalcBox.Value = (decimal)CalculateSpaceBuildTime(calcCP, 1); //todo allow configureable crew efficiency?
                    MaintenanceCalcBox.Value = (decimal)CalculateMaintenance((int)BuildTimeCalcBox.Value);
                    BountyCalcBox.Value = (decimal)CalculateBounty((int)CostCalcBox.Value, unit.length); //undefined length means the low break point is used
                }
                if (UnitRadioButton.Checked || GroundHeroRadioButton.Checked)
                {
                    CPCalcBox.Value = (decimal)CalculateGroundCP(avgdpsA, (float)hpBox.Value, ATypeComboBox.Text, (float)ShieldBox.Value, STypeComboBox.Text, (float)RegenBox.Value, defensemod, entities);
                }
            }
            
        }

        private void ChangeIconButtonStats_Click(object sender, EventArgs e)
        {
            unit unit = new unit();
            IconPickAndAdd ico = new IconPickAndAdd();
            if (AffilListBox.SelectedItems.Count > 0)
            {
                unit = entities.objects.FirstOrDefault(s => s.unitname == (string)AffilListBox.SelectedItem);
                ico.icon = unit.icon;
            }
            ico.entities = entities;
            ico.MTDArray = globals.MTDArray;
            ico.localmod = globals.LocalMod;
            ico.mainicon = getNonSubModFile("Art\\Textures\\MT_CommandBar.tga");
            ico.ShowDialog();

            if (ico.addedicon)
            {
                entities = ico.entities;
                globals.MTDArray = ico.MTDArray;
            }
            if(!ico.cancel) updateStatsIcon(ico.icon);

        }

        private void SetHeroBaseUnitButton_Click(object sender, EventArgs e)
        {
            if (AffilListBox.SelectedItems.Count > 0)
            {
                BaseHeroTextBox.Text = (string)AffilListBox.SelectedItem;
                unit unit = entities.objects.FirstOrDefault(s => s.unitname == (string)AffilListBox.SelectedItem);
                updateHeroIcon(unit.icon);
                bool spacebase = true;

                if (SpaceHeroRadioButton.Checked)
                {
                    SetHeroCopy(false, false);

                    bool prefind = false;
                    foreach (string tip in SplitXMLWhitespaceList(unit.tooltip))
                    {
                        if (tip.Contains("TEXT_TOOLTIP_COMMAND_"))
                        {
                            string str = Find_Text_Entry(tip, entities);
                            if(str.Contains(",")) FlagshipTextBox.Text = str.Substring(0, str.LastIndexOf(",")+1) + " SHIPNAMEHERE";
                            else FlagshipTextBox.Text = unit.username + ", SHIPNAMEHERE";
                            return;
                        }
                        if (prefind)
                        {
                            string str = Find_Text_Entry(tip, entities);
                            FlagshipTextBox.Text = str + ", SHIPNAMEHERE";
                            return;
                        }
                        if (tip == "TEXT_TOOLTIP_SEPARATOR_COMMANDS_BLOCK") prefind = true;
                    }
                }
                if (SpaceRadioButton.Checked)
                {
                    spacebase = false;
                    FlagshipTextBox.Text = unit.username + ", SHIPNAMEHERE";
                }
                SetHeroCopy(spacebase, false);
                if (unit.highlight != "")
                {
                    UnderlayComboBox.SelectedItem = unit.highlight;
                }
                else UnderlayComboBox.SelectedIndex = -1;
            }
            else MessageBox.Show("Select a unit to continue");
        }

        private void ChangeHeroIconButtonStats_Click(object sender, EventArgs e)
        {
            IconPickAndAdd ico = new IconPickAndAdd();
            if (!(HeroIconPictureBox.Tag is null))
            {
                ico.icon = (string)HeroIconPictureBox.Tag;
            }
            ico.entities = entities;
            ico.MTDArray = globals.MTDArray;
            ico.localmod = globals.LocalMod;
            ico.mainicon = getNonSubModFile("Art\\Textures\\MT_CommandBar.tga");
            ico.ShowDialog();

            if (ico.addedicon)
            {
                entities = ico.entities;
                globals.MTDArray = ico.MTDArray;
            }
            if (!ico.cancel) updateHeroIcon(ico.icon);
        }

        private void RankTierButton_Click(object sender, EventArgs e)
        {
            TierPick picker = new TierPick();
            picker.tier = (int)TierBox.Value;
            picker.ShowDialog();

            if (!picker.cancel) TierBox.Value = picker.tier;
        }

        private void CopyHeroNameTextBox_LostFocus(object sender, EventArgs e)
        {
            if(CopyHeroUserNameTextBox.Text == "")
            {
                string[] split = CopyHeroNameTextBox.Text.Split('_');
                CopyHeroUserNameTextBox.Text = split[0];
            }
            CopyHeroNameTextBox.Text = CopyHeroNameTextBox.Text.Replace(" ", "_").Replace("-", "_");
        }

        private void SetSoundSourceButton_Click(object sender, EventArgs e)
        {
            if (AffilListBox.SelectedItems.Count > 0) SoundSourceTextBox.Text = (string)AffilListBox.SelectedItem;
            else MessageBox.Show("Select a unit to continue");
        }

        private void ClearSoundSourceButton_Click(object sender, EventArgs e)
        {
            SoundSourceTextBox.Text = "";
        }

        private void SetFighterSourceButton_Click(object sender, EventArgs e)
        {
            if (AffilListBox.SelectedItems.Count > 0) FighterSourceTextBox.Text = (string)AffilListBox.SelectedItem;
            else MessageBox.Show("Select a unit to continue");
        }

        private void ClearFighterSourceButton_Click(object sender, EventArgs e)
        {
            FighterSourceTextBox.Text = "";
        }

        private void SpecializationClearButton_Click(object sender, EventArgs e)
        {
            SpecializationComboBox.SelectedIndex = -1;
        }

        private void Command1ComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if(Command1ComboBox.SelectedIndex == Command2ComboBox.SelectedIndex) Command2ComboBox.SelectedIndex = -1;
        }

        private void Command1Clear1Button_Click(object sender, EventArgs e)
        {
            Command1ComboBox.SelectedIndex = -1;
        }

        private void Command2ComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (Command1ComboBox.SelectedIndex == -1)
            {
                Command1ComboBox.SelectedIndex = Command2ComboBox.SelectedIndex;
                Command2ComboBox.SelectedIndex = -1;
            }
            if (Command1ComboBox.SelectedIndex == Command2ComboBox.SelectedIndex) Command2ComboBox.SelectedIndex = -1;
        }

        private void Command2Clear1Button_Click(object sender, EventArgs e)
        {
            Command2ComboBox.SelectedIndex = -1;
        }

        private void TierCodeTestButton_Click(object sender, EventArgs e)
        {
            bool none = true;
            XmlDocument testdoc = new XmlDocument();
            XmlNode testnode = testdoc.CreateElement("Abilities");
            testnode.AppendChild(testdoc.CreateTextNode("\n"));

            if (TierBox.Value > 0 || Command1ComboBox.SelectedIndex > -1 || Command2ComboBox.SelectedIndex > -1)
            {
                CommandTrait Nul = new CommandTrait
                {
                    attack = 0,
                    defense = 0,
                    speed = 0,
                    fow = 0,
                };
                CommandTrait one = Nul;
                if (Command1ComboBox.SelectedIndex > -1) one = (CommandTrait)Command1ComboBox.SelectedItem;
                CommandTrait two = Nul;
                if (Command2ComboBox.SelectedIndex > -1) two = (CommandTrait)Command2ComboBox.SelectedItem;

                WriteTierBonus(testdoc, testnode, globals.NewHeroGroundMode, (int)TierBox.Value, one, two);
                none = false;
            }
            if (SpecializationComboBox.SelectedIndex > -1)
            {
                WriteSpecialization(testdoc, testnode, globals.NewHeroGroundMode, (Specialization)SpecializationComboBox.SelectedItem);
                none = false;
            }
            if(none) MessageBox.Show("No bonus selected");
            else
            {
                TextDetail deets = new TextDetail();
                deets.detail = testnode.OuterXml;
                deets.Show();
            }
        }

        private void CalcCPForAllUnits(List<string> files, bool heromode)
        {
            foreach (string file in files)
            {
                CalcCPForAllButton.BeginInvoke(new Action(() => CalcCPForAllButton.Text = LastFolderOrFile(file)));
                CalcCPForAllButton.BeginInvoke(new Action(() => CalcCPForAllButton.Update()));
                XmlDocument doc = new XmlDocument();
                doc.PreserveWhitespace = true;
                doc.Load(file);
                bool savefile = false;
                XmlNode root = doc.DocumentElement;
                XmlNodeList unitcodes = root.SelectNodes("*");
                foreach (XmlNode unitcode in unitcodes)
                {
                    string unitname = unitcode.Attributes[0].Value;
                    bool spaceunit = true;
                    bool fighterunit = false;
                    //todo benchmark the two search options
                    //unit unit = Entities_ObjectsFirstOrDefault(unitname, entities); //This will not work for units added during the session
                    //todo categorize found units, continue if misc, set spaceunit value
                    unit unit = new unit();
                    if (heromode)
                    {
                        unit = entities.spaceHeroes.FirstOrDefault(s => s.unitname == unitname);
                        if (unit.unitname != unitname)
                        {
                            unit = entities.groundHeroes.FirstOrDefault(s => s.unitname == unitname);
                            spaceunit = false;
                        }
                        if (unit.unitname != unitname)
                        {
                            unit = entities.fighters.FirstOrDefault(s => s.unitname == unitname);
                            fighterunit = true;
                        }
                    }
                    else
                    {
                        unit = entities.spaceUnits.FirstOrDefault(s => s.unitname == unitname);
                        if (unit.unitname != unitname)
                        {
                            unit = entities.groundUnits.FirstOrDefault(s => s.unitname == unitname);
                            spaceunit = false;
                        }
                        if (unit.unitname != unitname)
                        {
                            unit = entities.fighters.FirstOrDefault(s => s.unitname == unitname);
                            fighterunit = true;
                        }
                    }
                    /*if (unit.unitname != unitname) //todo structures ground and space
                    {
                        unit = entities.spaceStructures.FirstOrDefault(s => s.unitname == unitname);
                        fighterunit = true;
                    }*/
                    if (unit.unitname != unitname) continue; //Safe to skip if no data found
                    if (unit.nocalc) continue;
                    if (fighterunit && unit.companyunits.Count > 0) continue; //Don't do squadrons
                    string lower = unit.unitname.ToLower();
                    if (spaceunit && unit.companyunits.Count > 0 && !lower.Contains("_group") && lower.Contains("template")) continue; //Don't do gunship squadrons, but do do gunship groups, but don't do gunship group templates. I love gunships

                    //todo for hash on full list, universal cp from unit. Also apply to Holocron sort. But that makes acctier awkward to get acctier once
                    double cp = 0;
                    double compcp = getComplementCP(unit, entities, true, spaceunit);
                    bool setCP = false;
                    bool setcomp = false;
                    if (!IsTransportObject(unit) && !IsHiddenObject(unit) && !IsDeathClone(unit) && !IsGroundWar(unit) && !IsMissionObject(unit) & !isContainer(unit))
                    {
                        if (unit.cp_baseID == -1) setCP = true; //-1 if the unit defines its own cp instead of inheriting, or if no cp is defined in the variant chain
                        if (!heromode || setCP)
                        {
                            if (fighterunit) cp = CalculateFighterCPfromUnit(unit, entities);
                            if (spaceunit)
                            {
                                float acctier = 0;
                                float range = 0;
                                if (unit.fightermode != fightermode.gunship)
                                {
                                    (range, acctier) = hardpointExamine(unit);
                                }
                                cp = CalculateSpaceCPfromUnit(unit, acctier, entities);
                            }
                            else cp = CalculateGroundCPfromUnit(unit, entities);

                            if (unit.cp_baseID > -1)
                            {
                                foreach (string parent in unit.variantchain)
                                {
                                    unit ancestor = Entities_ObjectsFirstOrDefault(parent, entities); //parents should always be pre-existing even if units have been added since load
                                    if (ancestor.unitname != parent) continue;
                                    else
                                    {
                                        if (ancestor.cp_baseID == -1)
                                        {
                                            double parentcp = 0; //todo univeral cp from unit
                                            if (fighterunit) parentcp = CalculateFighterCPfromUnit(ancestor, entities);
                                            if (spaceunit)
                                            {
                                                (float range, float acctier) = hardpointExamine(ancestor);
                                                parentcp = CalculateSpaceCPfromUnit(ancestor, acctier, entities);
                                            }
                                            else parentcp = CalculateGroundCPfromUnit(ancestor, entities);
                                            double parentcomp = getComplementCP(ancestor, entities, true, spaceunit);
                                            if (cp != parentcp) setCP = true;
                                            if (compcp != parentcomp) setcomp = true;
                                            break;
                                        }
                                    }
                                }
                            }
                        }
                    }
                    string format = "0";
                    if (fighterunit) format = "0.##";
                    if (setCP)
                    {
                        if(!(cp is double.NaN || cp <= 0)) WriteXMLTag("AI_Combat_Power", cp.ToString(format), doc, unitcode);
                    }
                    if (setCP || setcomp)
                    {
                        savefile = true;
                        if (spaceunit && !fighterunit)
                        {
                            int length = unit.length;
                            if (!heromode)
                            {
                                int cost = CalculateSpaceCost(cp);
                                WriteXMLTag("Build_Cost_Credits", cost.ToString("0"), doc, unitcode);
                                if (length > 0) //Pre EawX_Length field or if it was forgotten, these are not trustworthy
                                {
                                    WriteXMLTag("Encyclopedia_Unit_Class", "Ship Crews Cost: " + CalculateCrewCost(length, unit.crew_efficiency).ToString("#,0"), doc, unitcode);
                                    int buildtime = CalculateSpaceBuildTime(cp, unit.crew_efficiency);
                                    WriteXMLTag("Build_Time_Seconds", buildtime.ToString("0"), doc, unitcode);
                                    WriteXMLTag("Maintenance_Cost", CalculateMaintenance(buildtime).ToString("0"), doc, unitcode);
                                    WriteXMLTag("Override_Bounty_SP", CalculateBounty(cost, length).ToString("0"), doc, unitcode);
                                }
                            }
                            if (length < 0) length = 20000; //Technically untrustworthy, but this probably works in practice
                            WriteXMLTag("Population_Value", CalculateSpacePop(cp, length).ToString("0"), doc, unitcode);
                        }
                    }
                }

                if (savefile)
                {
                    doc.Save(file);
                    string killws = File.ReadAllText(file).Replace(" />","/>").Replace("\"1.0\" encoding=\"ASCII\"","'1.0' encoding='ASCII'");
                    File.WriteAllText(file, killws);
                }
            }
        }

        private void DevModeUnitPass()
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            CalcCPForAllUnits(getModFiles("XML\\Units", "*.xml", entities), false);
            CalcCPForAllUnits(getModFiles("XML\\Heroes", "*.xml", entities), false);
            Thread.CurrentThread.CurrentCulture = globals.UIculture;
            if (globals.autopen) this.BeginInvoke(new Action(() => this.Close()));
            else MessageBox.Show("Checked all unit combat power");
        }

        private void CalcCPForAllButton_Click(object sender, EventArgs e)
        {
            DevModeUnitPass();
        }

        private void ClearUnderlayButton_Click(object sender, EventArgs e)
        {
            UnderlayComboBox.SelectedIndex = -1;
        }

        private void ChangeHighlightButton_Click(object sender, EventArgs e)
        {
            HighlightPick hil = new HighlightPick();
            if (UnderlayComboBox.SelectedIndex >= 0)
            {
                hil.highlight = (string)UnderlayComboBox.SelectedItem;
            }
            hil.ShowDialog();

            if (!hil.cancel) UnderlayComboBox.SelectedItem = hil.highlight;
        }

        //leave below this point alone
    }
}
