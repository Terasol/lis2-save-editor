using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace lis2_save_editor
{
    // Reference-data pipeline (see the game-reference-data spec): loads completed saves,
    // unions their shipped content, and either splices the rows missing from GameInfo.cs
    // ("generate") or asserts every content reference in every save resolves in the compiled
    // tables ("verify").
    //
    // Deliberately not generated: fact assets and enum-fact choices — newer saves carry no
    // fact debug data (FactsSaveData is empty in every post-E3 save), and human-readable
    // names for GUID-only families (outfits, cinematics, collectibles, objectives, journal
    // pages, SMS) come from cooked game files; until then those rows use the GUID string as
    // the name, the precedent set by LIS2_SMSNames/LIS2_JournalPageNames. Tracked as R5.
    class Refgen
    {
        static string sGameInfoPath;

        static int Main(string[] args)
        {
            if (args.Length < 2) { Console.WriteLine("usage: refgen generate|verify <savesdir> [GameInfo.cs]"); return 2; }
            sGameInfoPath = args.Length > 2 ? Path.GetFullPath(args[2]) : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "lis2-save-editor", "GameInfo.cs"));
            string mode = args[0];
            if (mode == "generate") return DoGenerate(args[1]) ? 0 : 1;
            if (mode == "verify") return DoVerify(args[1]) ? 0 : 1;
            Console.WriteLine("usage: refgen generate|verify <savesdir> [GameInfo.cs]");
            return 2;
        }

        // ---------------- content collected from the saves ----------------
        class LevelAgg
        {
            public string Name = "";
            public Dictionary<string, InteractionActor> Interactors = new Dictionary<string, InteractionActor>();
            public Dictionary<string, SeqAgg> Seqs = new Dictionary<string, SeqAgg>();
            public HashSet<string> FuncKeys = new HashSet<string>();
            public List<LevelFunctionObject> Functions = new List<LevelFunctionObject>();
            public HashSet<string> DelayKeys = new HashSet<string>();
            public List<DelayedEventObject> Delayed = new List<DelayedEventObject>();
            public HashSet<string> POIs = new HashSet<string>();
            public HashSet<string> Wuis = new HashSet<string>();
            public HashSet<string> Movies = new HashSet<string>();
        }
        class SeqAgg
        {
            public string ActorName = "";
            public string DebugReq = "";
            public string Slot = "";
            public string Play = "";
            public string Stop = "";
            public string Loop = "";
            public string Event = "";
        }

        static Dictionary<string, LevelAgg> Levels = new Dictionary<string, LevelAgg>();
        static List<OutfitObject> Outfits = new List<OutfitObject>();
        static HashSet<string> OutfitKeys = new HashSet<string>();
        static List<InventoryObject> InventoryItems = new List<InventoryObject>();
        static HashSet<string> InventoryKeys = new HashSet<string>();
        static Dictionary<string, string> SeenPics = new Dictionary<string, string>(); // guid -> name
        static List<DrawingObject> Drawings = new List<DrawingObject>();
        static HashSet<string> DrawingKeys = new HashSet<string>();
        static List<CinematicObject> Cinematics = new List<CinematicObject>();
        static HashSet<string> CinematicKeys = new HashSet<string>();
        static HashSet<string> Collectibles = new HashSet<string>();
        static HashSet<string> Objectives = new HashSet<string>();
        static HashSet<string> Sms = new HashSet<string>();
        static HashSet<string> SmsGroups = new HashSet<string>();
        static HashSet<string> Journal = new HashSet<string>();
        static HashSet<string> FactNote = new HashSet<string>();

        // ---------------- dynamic tree helpers ----------------
        static bool IsDict(dynamic v) { return v is IDictionary<string, object>; }
        static dynamic At(dynamic holder, string k)
        {
            if (holder == null) return null;
            if (IsDict(holder))
            {
                IDictionary<string, object> dd = holder;
                return dd.ContainsKey(k) ? dd[k] : null;
            }
            try { dynamic v = holder.Value; if (v != null) return At(v, k); } catch (Exception) { }
            return null;
        }
        static List<dynamic> Items(dynamic prop)
        {
            if (prop == null) return new List<dynamic>();
            List<dynamic> l;
            try { l = (List<dynamic>)prop.Value; } catch (Exception) { return new List<dynamic>(); }
            string et = "";
            try { et = prop.ElementType; } catch (Exception) { }
            if (et == "StructProperty")
            {
                if (l.Count > 0 && IsDict(l[0])) return l.Skip(1).ToList(); // struct metadata dict
                return l; // arrays of Guid-typed structs hold property objects directly
            }
            return l;
        }
        static string S(dynamic p)
        {
            if (p == null) return "";
            object v;
            try { v = p.Value; } catch (Exception) { return ""; }
            return v == null ? "" : Convert.ToString(v);
        }
        static Guid G(dynamic v)
        {
            try { return (Guid)v; } catch (Exception) { }
            try { string s = Convert.ToString(v); if (s.Length >= 32) return new Guid(s); } catch (Exception) { }
            try { dynamic d = At(v, "Guid"); if (d != null) return G(d); } catch (Exception) { }
            try { dynamic vv = v.Value; if (vv != null) return G(vv); } catch (Exception) { }
            return Guid.Empty;
        }
        static Guid GC(dynamic dictEntry, string key)
        {
            dynamic v = At(dictEntry, key);
            return v == null ? Guid.Empty : G(v);
        }
        static string Gs(Guid g) { return g.ToString().ToLowerInvariant(); }
        static string KeyStr(dynamic k)
        {
            try { return Convert.ToString(k.Value); } catch (Exception) { return Convert.ToString(k); }
        }
        static string Esc(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }

        // ---------------- extraction ----------------
        static void CollectLevel(dynamic lvl)
        {
            string name = S(At(lvl, "LevelName"));
            if (name == "" || name == "None") return;
            if (!Levels.ContainsKey(name)) Levels[name] = new LevelAgg();
            var agg = Levels[name];
            agg.Name = name;

            dynamic isd = At(lvl, "InteractionsSaveData");
            if (isd != null)
                foreach (dynamic actor in Items(At(isd, "InteractionActors")))
                {
                    var aname = S(At(actor, "InteractionActorName"));
                    if (aname == "") continue;
                    if (!agg.Interactors.ContainsKey(aname))
                    {
                        var ia = new InteractionActor();
                        ia.Name = aname;
                        ia.ClassicInteractions = new Dictionary<Guid, string>();
                        ia.DanielInteractions = new Dictionary<Guid, string>();
                        agg.Interactors[aname] = ia;
                    }
                    var act = agg.Interactors[aname];
                    foreach (dynamic it in Items(At(actor, "ClassicInteractions")))
                        act.ClassicInteractions[GC(it, "InteractionGuid")] = S(At(it, "InteractionNameForDebug"));
                    foreach (dynamic it in Items(At(actor, "DanielInteractions")))
                        act.DanielInteractions[GC(it, "InteractionGuid")] = S(At(it, "InteractionNameForDebug"));
                }

            dynamic poi = At(lvl, "PointsOfInterestSaveData");
            if (poi != null) foreach (dynamic p in Items(poi)) agg.POIs.Add(S(At(p, "PointOfInterestActorName")));
            dynamic wui = At(lvl, "WuiVolumeGatesSaveData");
            if (wui != null) foreach (dynamic p in Items(wui)) agg.Wuis.Add(S(At(p, "WuiVolumeGateActorName")));
            dynamic cri = At(lvl, "CriWareMoviesSaveData");
            if (cri != null) foreach (dynamic m in Items(At(cri, "PlayingCriWareMovies"))) agg.Movies.Add(S(At(m, "ActorWithManaComponentName")));

            dynamic de = At(lvl, "DelayedEventsSaveData");
            if (de != null)
                foreach (dynamic evt in Items(At(de, "DelayedEvents")))
                {
                    dynamic idp = At(evt, "DelayedEventID");
                    if (idp == null) continue;
                    var d = new DelayedEventObject();
                    d.ID = (int)idp.Value;
                    d.ActorName = S(At(evt, "LevelScriptActorName"));
                    d.FunctionName = S(At(evt, "ExecutionFunction"));
                    string key = d.ID + "|" + d.ActorName + "|" + d.FunctionName;
                    if (!agg.DelayKeys.Contains(key))
                    {
                        agg.DelayKeys.Add(key);
                        agg.Delayed.Add(d);
                        AddFunc(agg, d.FunctionName, "DelayedEvent");
                    }
                }

            dynamic lc = At(lvl, "LevelChangesSaveData");
            if (lc != null)
            {
                foreach (dynamic s in Items(At(lc, "PlayingLevelSequences")))
                {
                    var seq = SeqOf(agg, S(At(s, "LevelSequenceActorName")));
                    if (S(At(s, "IGESlotName")) != "") seq.Slot = S(At(s, "IGESlotName"));
                }
                foreach (dynamic s in Items(At(lc, "StoppedLevelSequences")))
                    SeqOf(agg, S(At(s, "LevelSequenceActorName"))).DebugReq = S(At(s, "DebugRequesterName"));
                foreach (string t in new string[] { "Play", "Stop", "HasLooped", "Event" })
                    foreach (dynamic s in Items(At(lc, "LevelSequenceOn" + t + "BindingsSaveData")))
                    {
                        var seq = SeqOf(agg, S(At(s, "LevelSequenceActorName")));
                        string fn = S(At(s, "LevelScriptFunctionName"));
                        if (t == "Play") seq.Play = fn;
                        else if (t == "Stop") seq.Stop = fn;
                        else if (t == "HasLooped") seq.Loop = fn;
                        else seq.Event = fn;
                        if (fn != "") AddFunc(agg, fn, "On" + t);
                    }
            }
        }

        static SeqAgg SeqOf(LevelAgg agg, string actor)
        {
            if (!agg.Seqs.ContainsKey(actor)) agg.Seqs[actor] = new SeqAgg();
            return agg.Seqs[actor];
        }
        static void AddFunc(LevelAgg agg, string fn, string type)
        {
            string key = fn + "|" + type;
            if (fn == "" || agg.FuncKeys.Contains(key)) return;
            agg.FuncKeys.Add(key);
            var f = new LevelFunctionObject();
            f.Name = fn;
            f.Type = type;
            agg.Functions.Add(f);
        }

        static void CollectSections(dynamic sec)
        {
            dynamic outf = At(sec, "Outfits");
            if (outf != null)
                foreach (var kv in (Dictionary<dynamic, dynamic>)outf.Value)
                {
                    string owner = KeyStr(kv.Key);
                    dynamic v = kv.Value;
                    foreach (dynamic it in Items(At(v, "Items")))
                    {
                        Guid g = GC(it, "Guid");
                        if (g == Guid.Empty || OutfitKeys.Contains(Gs(g))) continue;
                        OutfitKeys.Add(Gs(g));
                        var o = new OutfitObject();
                        o.GUID = g;
                        o.Name = Gs(g); // saves carry no outfit asset names (R5)
                        o.Slot = S(At(it, "Slot"));
                        o.Owner = owner;
                        Outfits.Add(o);
                    }
                }

            foreach (string owner in new string[] { "Player", "BrotherAI" })
            {
                string pref = owner == "Player" ? "Player" : "AI";
                dynamic os = At(sec, owner + "SaveData");
                if (os == null) continue;
                dynamic inv = At(os, pref + "InventorySaveData");
                if (inv == null) continue;
                foreach (string type in new string[] { "Inventory", "BackPack", "Pockets" })
                    foreach (dynamic it in Items(At(inv, type + "Items")))
                    {
                        string id = S(At(it, "PickupID"));
                        if (id == "") continue;
                        string key = id + "|" + type + "|" + owner;
                        if (InventoryKeys.Contains(key)) continue;
                        InventoryKeys.Add(key);
                        var o = new InventoryObject();
                        o.ID = id;
                        o.Type = type;
                        o.Owner = owner;
                        InventoryItems.Add(o);
                    }
            }

            dynamic sp = At(sec, "ShowPicturesSaveData");
            if (sp != null)
                foreach (dynamic p in Items(At(sp, "AllShowPictureIDSeen")))
                {
                    dynamic spid = At(p, "ShowPictureID");
                    string n = spid == null ? "" : S(At(spid, "Name"));
                    Guid g = spid == null ? Guid.Empty : G(At(spid, "NameGuid"));
                    if (g != Guid.Empty && n != "") SeenPics[Gs(g)] = n;
                }

            dynamic ps = At(sec, "PlayerSaveData");
            if (ps != null)
            {
                dynamic dsd = At(ps, "DrawSequenceSaveData");
                if (dsd != null)
                    foreach (dynamic it in Items(At(dsd, "DrawSequenceItemSaveDatas")))
                    {
                        dynamic did = At(it, "DrawSequenceID");
                        string n = did == null ? "" : S(At(did, "Name"));
                        Guid g = did == null ? Guid.Empty : G(At(did, "NameGuid"));
                        if (g == Guid.Empty || n == "" || DrawingKeys.Contains(Gs(g))) continue;
                        DrawingKeys.Add(Gs(g));
                        int zones = 0;
                        dynamic land = At(it, "LandscapeItemSaveDatas");
                        if (land != null) zones = (int)land.ElementCount;
                        var d = new DrawingObject();
                        d.GUID = g;
                        d.Name = n;
                        d.ZoneCount = zones;
                        Drawings.Add(d);
                    }
            }

            dynamic col = At(sec, "CollectiblesSaveData");
            if (col != null) foreach (dynamic it in Items(At(col, "Items"))) { Guid g = GC(it, "CollectibleGUID"); if (g != Guid.Empty) Collectibles.Add(Gs(g)); }
            dynamic obj = At(sec, "ObjectiveSaveData");
            if (obj != null) foreach (dynamic it in Items(At(obj, "ObjectiveSaveDataItems"))) { Guid g = GC(it, "ObjectiveGUID"); if (g != Guid.Empty) Objectives.Add(Gs(g)); }
            dynamic ph = At(sec, "PhoneSaveData");
            if (ph != null)
            {
                foreach (dynamic m in Items(At(ph, "ReadedMessages"))) Sms.Add(Gs(G(m)));
                foreach (dynamic m in Items(At(ph, "RegisteredGroupMessages"))) SmsGroups.Add(Gs(G(m)));
            }
            dynamic jr = At(sec, "JournalSaveData");
            if (jr != null) foreach (dynamic p in Items(At(jr, "SeenPages"))) { Guid g = GC(p, "Guid"); if (g != Guid.Empty) Journal.Add(Gs(g)); }
            dynamic facts = At(sec, "FactsSaveData");
            if (facts != null && facts.ElementCount == 0) FactNote.Add("facts-empty");
        }

        static void CollectCinematics(GameSave g)
        {
            dynamic ch = At(g.Data, "CinematicHistorySaveData");
            if (ch == null) return;
            dynamic sub = At(ch, "SubcontextCinematicHistorySaveData");
            if (sub == null) return;
            foreach (var kv in (Dictionary<dynamic, dynamic>)sub.Value)
            {
                string subid = KeyStr(kv.Key);
                dynamic v = kv.Value;
                foreach (dynamic cin in Items(At(v, "PlayedCinematics")))
                {
                    Guid cid = GC(cin, "Key");
                    if (cid == Guid.Empty || CinematicKeys.Contains(Gs(cid))) continue;
                    CinematicKeys.Add(Gs(cid));
                    var conds = new List<string>();
                    dynamic condArr = At(At(cin, "Value"), "Conditions");
                    foreach (dynamic c in Items(condArr)) conds.Add(Gs(GC(c, "Key")));
                    var o = new CinematicObject();
                    o.GUID = cid;
                    o.Name = Gs(cid); // saves carry no cinematic asset names (R5)
                    o.SubcontextID = subid;
                    o.Conditions = conds.ToArray();
                    Cinematics.Add(o);
                }
            }
        }

        static HashSet<string> LoadedSaves = new HashSet<string>();
        static void LoadAll(string dir)
        {
            foreach (var f in Directory.GetFiles(dir, "*.sav", SearchOption.AllDirectories).OrderBy(x => x))
            {
                var g = new GameSave();
                g.ReadSaveFromFile(f);
                if (!g.SaveIsValid.Status) { Console.WriteLine("SKIP " + f + ": " + g.SaveIsValid.ErrorMessage); continue; }
                LoadedSaves.Add(f);

                dynamic cur = At(g.Data, "CurrentSubContextSaveData").Value;
                foreach (dynamic lvl in Items(At(cur, "LevelsSaveData"))) CollectLevel(lvl);
                CollectSections(cur);
                dynamic cp = At(g.Data, "CheckpointHistory");
                if (cp != null)
                    foreach (dynamic cpd in Items(cp))
                    {
                        foreach (dynamic lvl in Items(At(cpd, "LevelsSaveData"))) CollectLevel(lvl);
                        CollectSections(cpd);
                    }
                CollectCinematics(g);
            }
            Console.WriteLine("loaded " + LoadedSaves.Count + " saves | levels=" + Levels.Count + " outfits=" + Outfits.Count + " pics=" + SeenPics.Count +
                " drawings=" + Drawings.Count + " inventory=" + InventoryItems.Count + " cinematics=" + Cinematics.Count +
                " collectibles=" + Collectibles.Count + " objectives=" + Objectives.Count + " sms=" + Sms.Count +
                " groups=" + SmsGroups.Count + " journal=" + Journal.Count +
                (FactNote.Count > 0 ? " (newer saves carry no fact data: facts/enum-choices NOT generated, R5)" : ""));
        }

        // ---------------- GameInfo.cs splicing ----------------
        static int FindTableClose(string text, string declMarker)
        {
            int i = text.IndexOf(declMarker, StringComparison.Ordinal);
            if (i < 0) throw new Exception("table not found: " + declMarker);
            int open = text.IndexOf('{', i);
            int depth = 0;
            for (int j = open; j < text.Length; j++)
            {
                if (text[j] == '{') depth++;
                else if (text[j] == '}') { depth--; if (depth == 0) return j; }
            }
            throw new Exception("unterminated table: " + declMarker);
        }
        static string TableText(string text, string declMarker)
        {
            int i = text.IndexOf(declMarker, StringComparison.Ordinal);
            int close = FindTableClose(text, declMarker);
            return text.Substring(i, close - i + 1);
        }
        static string InsertRows(string text, string declMarker, string rows)
        {
            if (rows.Length == 0) return text;
            int close = FindTableClose(text, declMarker);
            return text.Substring(0, close) + Environment.NewLine + "            //generated-from-saves by refgen" + Environment.NewLine + rows + text.Substring(close);
        }
        static bool Has(string tableText, string needle)
        {
            return tableText.ToLowerInvariant().Contains(needle.ToLowerInvariant());
        }

        static string GuidDictRows(string tableText, HashSet<string> guids)
        {
            var sb = "";
            foreach (var g in guids)
                if (!Has(tableText, "\"" + g + "\""))
                    sb += "            {\"" + g + "\", new Guid(\"" + g + "\")}," + Environment.NewLine;
            return sb;
        }

        static bool DoGenerate(string dir)
        {
            LoadAll(dir);
            string text = File.ReadAllText(sGameInfoPath);

            string t;
            t = TableText(text, "static Dictionary<string, Guid> LIS2_SeenPicturesNames = new");
            {
                var rowsSp = "";
                foreach (var kv2 in SeenPics)
                    if (!Has(t, "\"" + kv2.Key + "\""))
                        rowsSp += "            {\"" + Esc(kv2.Value) + "\", new Guid(\"" + kv2.Key + "\")}," + Environment.NewLine;
                text = InsertRows(text, "static Dictionary<string, Guid> LIS2_SeenPicturesNames = new", rowsSp);
            }
            t = TableText(text, "static Dictionary<string, Guid> LIS2_CollectibleNames = new");
            text = InsertRows(text, "static Dictionary<string, Guid> LIS2_CollectibleNames = new", GuidDictRows(t, Collectibles));
            t = TableText(text, "static Dictionary<string, Guid> LIS2_ObjectiveNames = new");
            text = InsertRows(text, "static Dictionary<string, Guid> LIS2_ObjectiveNames = new", GuidDictRows(t, Objectives));
            t = TableText(text, "static Dictionary<string, Guid> LIS2_SMSNames = new");
            text = InsertRows(text, "static Dictionary<string, Guid> LIS2_SMSNames = new", GuidDictRows(t, Sms));
            t = TableText(text, "static Dictionary<string, Guid> LIS2_SMSGroupNames = new");
            text = InsertRows(text, "static Dictionary<string, Guid> LIS2_SMSGroupNames = new", GuidDictRows(t, SmsGroups));
            t = TableText(text, "static Dictionary<string, Guid> LIS2_JournalPageNames = new");
            text = InsertRows(text, "static Dictionary<string, Guid> LIS2_JournalPageNames = new", GuidDictRows(t, Journal));

            t = TableText(text, "static List<OutfitObject> LIS2_Outfits = new");
            string rows = "";
            foreach (var o in Outfits)
                if (!Has(t, "\"" + Gs(o.GUID) + "\""))
                    rows += "            new OutfitObject { GUID = new Guid(\"" + Gs(o.GUID) + "\"), Name = \"" + Esc(o.Name) + "\", Slot = \"" + Esc(o.Slot) + "\", Owner = \"" + Esc(o.Owner) + "\" }," + Environment.NewLine;
            text = InsertRows(text, "static List<OutfitObject> LIS2_Outfits = new", rows);

            t = TableText(text, "static List<InventoryObject> LIS2_InventoryItems = new");
            rows = "";
            foreach (var i in InventoryItems)
                if (!Has(t, "ID = \"" + Esc(i.ID) + "\", Type = \"" + i.Type + "\", Owner = \"" + i.Owner + "\""))
                    rows += "            new InventoryObject { ID = \"" + Esc(i.ID) + "\", Type = \"" + i.Type + "\", Owner = \"" + i.Owner + "\" }," + Environment.NewLine;
            text = InsertRows(text, "static List<InventoryObject> LIS2_InventoryItems = new", rows);

            t = TableText(text, "static List<DrawingObject> LIS2_DrawingNames = new");
            rows = "";
            foreach (var d in Drawings)
                if (!Has(t, "\"" + Gs(d.GUID) + "\""))
                    rows += "            new DrawingObject { GUID = new Guid(\"" + Gs(d.GUID) + "\"), Name = \"" + Esc(d.Name) + "\", ZoneCount = " + d.ZoneCount + " }," + Environment.NewLine;
            text = InsertRows(text, "static List<DrawingObject> LIS2_DrawingNames = new", rows);

            t = TableText(text, "static List<CinematicObject> LIS2_Cinematics = new");
            rows = "";
            foreach (var c in Cinematics)
                if (!Has(t, "\"" + Gs(c.GUID) + "\""))
                    rows += "            new CinematicObject { GUID = new Guid(\"" + Gs(c.GUID) + "\"), Name = \"" + Esc(c.Name) + "\", SubcontextID = \"" + Esc(c.SubcontextID) + "\", Conditions = new string[] { " + string.Join("", c.Conditions.Select(x => "\"" + Esc(x) + "\", ")) + " } }," + Environment.NewLine;
            text = InsertRows(text, "static List<CinematicObject> LIS2_Cinematics = new", rows);

            t = TableText(text, "static List<LevelObject> LIS2_Levels = new");
            rows = "";
            var newLevelNames = new List<string>();
            foreach (var kv in Levels)
            {
                if (t.Contains("                    Name = \"" + Esc(kv.Key) + "\",")) continue;
                newLevelNames.Add(kv.Key);
                rows += LevelRow(kv.Value);
            }
            text = InsertRows(text, "static List<LevelObject> LIS2_Levels = new", rows);
            Console.WriteLine("new levels added: " + (newLevelNames.Count));
            foreach (var n in newLevelNames) Console.WriteLine("  + " + n);

            File.WriteAllText(sGameInfoPath, text);
            Console.WriteLine("GameInfo.cs regenerated: " + sGameInfoPath);
            return true;
        }

        static string LevelRow(LevelAgg a)
        {
            string r = "            {" + Environment.NewLine + "                new LevelObject()" + Environment.NewLine + "                {" + Environment.NewLine;
            r += "                    Name = \"" + Esc(a.Name) + "\"," + Environment.NewLine;
            r += "                    Interactions = new List<InteractionActor>()" + Environment.NewLine + "                    {" + Environment.NewLine;
            foreach (var i in a.Interactors.Values)
            {
                r += "                        new InteractionActor()" + Environment.NewLine + "                        {" + Environment.NewLine;
                r += "                            Name = \"" + Esc(i.Name) + "\"," + Environment.NewLine;
                r += "                            ClassicInteractions = new Dictionary<Guid, string>()" + Environment.NewLine + "                            {" + Environment.NewLine;
                foreach (var kv in i.ClassicInteractions) r += "                                { new Guid(\"" + Gs(kv.Key) + "\"), \"" + Esc(kv.Value) + "\" }," + Environment.NewLine;
                r += "                            }," + Environment.NewLine;
                r += "                            DanielInteractions = new Dictionary<Guid, string>()" + Environment.NewLine + "                            {" + Environment.NewLine;
                foreach (var kv in i.DanielInteractions) r += "                                { new Guid(\"" + Gs(kv.Key) + "\"), \"" + Esc(kv.Value) + "\" }," + Environment.NewLine;
                r += "                            }," + Environment.NewLine;
                r += "                        }," + Environment.NewLine;
            }
            r += "                    }," + Environment.NewLine;
            r += "                    LevelSequences = new List<LevelSequenceObject>()" + Environment.NewLine + "                    {" + Environment.NewLine;
            foreach (var s in a.Seqs.Values)
                r += "                        new LevelSequenceObject { ActorName = \"" + Esc(s.ActorName) + "\", DebugRequesterName = \"" + Esc(s.DebugReq) + "\", SlotName = \"" + Esc(s.Slot) + "\", OnPlayFunctionName = \"" + Esc(s.Play) + "\", OnStopFunctionName = \"" + Esc(s.Stop) + "\", OnHasLoopedFunctionName = \"" + Esc(s.Loop) + "\", OnEventFunctionName = \"" + Esc(s.Event) + "\" }," + Environment.NewLine;
            r += "                    }," + Environment.NewLine;
            r += "                    LevelFunctions = new List<LevelFunctionObject>()" + Environment.NewLine + "                    {" + Environment.NewLine;
            foreach (var f in a.Functions)
                r += "                        new LevelFunctionObject { Name = \"" + Esc(f.Name) + "\", Type = \"" + f.Type + "\" }," + Environment.NewLine;
            r += "                    }," + Environment.NewLine;
            r += "                    DelayedEvents = new List<DelayedEventObject>()" + Environment.NewLine + "                    {" + Environment.NewLine;
            foreach (var d in a.Delayed)
                r += "                        new DelayedEventObject { ID = " + d.ID + ", ActorName = \"" + Esc(d.ActorName) + "\", FunctionName = \"" + Esc(d.FunctionName) + "\" }," + Environment.NewLine;
            r += "                    }," + Environment.NewLine;
            r += "                    PointsOfInterest = new string[]" + Environment.NewLine + "                    {" + Environment.NewLine;
            foreach (var p in a.POIs) r += "                        \"" + Esc(p) + "\"," + Environment.NewLine;
            r += "                    }," + Environment.NewLine;
            r += "                    WuiVolumes = new string[]" + Environment.NewLine + "                    {" + Environment.NewLine;
            foreach (var p in a.Wuis) r += "                        \"" + Esc(p) + "\"," + Environment.NewLine;
            r += "                    }," + Environment.NewLine;
            r += "                    CriWareMovies = new string[]" + Environment.NewLine + "                    {" + Environment.NewLine;
            foreach (var p in a.Movies) r += "                        \"" + Esc(p) + "\"," + Environment.NewLine;
            r += "                    }," + Environment.NewLine;
            r += "                }" + Environment.NewLine + "            }," + Environment.NewLine;
            return r;
        }

        static bool DoVerify(string dir)
        {
            LoadAll(dir);
            int missing = 0;
            foreach (var kv in Levels)
                if (GameInfo.LIS2_Levels.Find(x => x.Name == kv.Key) == null) { Console.WriteLine("MISSING LEVEL " + kv.Key); missing++; }
            foreach (var o in Outfits)
                if (!GameInfo.LIS2_Outfits.Any(x => Gs(x.GUID) == Gs(o.GUID))) { Console.WriteLine("MISSING OUTFIT " + Gs(o.GUID)); missing++; }
            foreach (var i in InventoryItems)
                if (!GameInfo.LIS2_InventoryItems.Any(x => x.ID == i.ID && x.Type == i.Type && x.Owner == i.Owner)) { Console.WriteLine("MISSING INVENTORY " + i.ID + "|" + i.Type + "|" + i.Owner); missing++; }
            foreach (var d in Drawings)
                if (!GameInfo.LIS2_DrawingNames.Any(x => Gs(x.GUID) == Gs(d.GUID))) { Console.WriteLine("MISSING DRAWING " + Gs(d.GUID)); missing++; }
            foreach (var c in Cinematics)
                if (!GameInfo.LIS2_Cinematics.Any(x => Gs(x.GUID) == Gs(c.GUID))) { Console.WriteLine("MISSING CINEMATIC " + Gs(c.GUID)); missing++; }
            foreach (var g in SeenPics.Keys)
                if (!GameInfo.LIS2_SeenPicturesNames.ContainsValue(new Guid(g))) { Console.WriteLine("MISSING PICTURE " + g); missing++; }
            foreach (var g in Collectibles)
                if (!GameInfo.LIS2_CollectibleNames.ContainsValue(new Guid(g))) { Console.WriteLine("MISSING COLLECTIBLE " + g); missing++; }
            foreach (var g in Objectives)
                if (!GameInfo.LIS2_ObjectiveNames.ContainsValue(new Guid(g))) { Console.WriteLine("MISSING OBJECTIVE " + g); missing++; }
            foreach (var g in Sms)
                if (!GameInfo.LIS2_SMSNames.ContainsValue(new Guid(g))) { Console.WriteLine("MISSING SMS " + g); missing++; }
            foreach (var g in SmsGroups)
                if (!GameInfo.LIS2_SMSGroupNames.ContainsValue(new Guid(g))) { Console.WriteLine("MISSING SMS GROUP " + g); missing++; }
            foreach (var g in Journal)
                if (!GameInfo.LIS2_JournalPageNames.ContainsValue(new Guid(g))) { Console.WriteLine("MISSING JOURNAL PAGE " + g); missing++; }
            Console.WriteLine((missing == 0 ? "ALL CONTENT RESOLVES (" : missing + " MISSING REFERENCES (") + LoadedSaves.Count + " saves)");
            return missing == 0;
        }
    }
}
