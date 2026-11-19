using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Purchasing;
using System.Linq;
using System.Text;

namespace CardData
{
    public struct CardData
    {
        public string name;

        public string rarity;

        public string type;

        public int cost;

        public HashSet<CardTag> tags;

        public string Class;

        public string expansion;

        //public List<int> token_list;
        public bool not_for_sale;
        public string attack;
        public string health;
        public string effect;
        public string displayType;
        public bool processed;
        public List<string> scripts;
        public List<string> names;
    }
    public static class CDJsonUtils
    {
        static Dictionary<int, List<string>> scriptpaths;

        public static Dictionary<int, List<string>> Scriptpaths
        {
            get
            {
                if (scriptpaths == null)
                {
                    TextAsset json = Resources.Load<TextAsset>("CardData/Scripts/cardScriptsPaths");
                    //Debug.Log(json);
                    Dictionary<string, object> decodedJSON = JSONToDict(json.text);
                    scriptpaths = new();
                    foreach (KeyValuePair<string, object> item in decodedJSON)
                    {
                        List<string> strings = new();
                        foreach (object item1 in (List<object>)item.Value) { strings.Add((string)item1); }
                        scriptpaths.Add(int.Parse(item.Key), strings);
                    }
                }
                return scriptpaths;
            }
        }
        public readonly static Dictionary<string, string> expansionMapping = new() {//Maps JSON name to folder name
            {"Základ", "V2"},
            {"PTMM","GULAG" }
        };
        public static List<object> JSONToList(string json)
        {
            object decodedJSON = MiniJson.JsonDecode(json);
            return (List<object>)decodedJSON;
        }
        public static Dictionary<string, object> JSONToDict(string json)
        {
            object decodedJSON = MiniJson.JsonDecode(json);
            var x = (Dictionary<string, object>)decodedJSON;
            return x;
        }

        static Dictionary<string, Dictionary<string, string>> ParseExtraJSON()
        {
            List<object> extraloadList = JSONToList(Resources.Load<TextAsset>("CardData/extraCardData").text);
            Dictionary<string, Dictionary<string, string>> extraData = new();
            foreach (var (item, stats) in from Dictionary<string, object> item in extraloadList
                                          select (item, ((string)item["Staty"]).Split("/")))
            {
                extraData.Add((string)item["Název"], new()
                {
                    { "Attack", stats[0] },
                    { "Health", stats[1] },
                    { "Effect", (string)item["Effect"] },
                    { "Typ", (string)item["Typ"] },
                    { "Rarity", (string)item["Rarity"] }
                });
            }

            return extraData;
        }
        public static Dictionary<int, CardData> LoadCardDatabase()
        {
            Dictionary<string, Dictionary<string, string>> extraData = ParseExtraJSON();
            Dictionary<int, CardData> CardDatabase = new();
            foreach (var (id, value) in from pair in JSONToDict(Resources.Load<TextAsset>("CardData/cards").text)
                                        select (int.Parse(pair.Key), (Dictionary<string, object>)pair.Value))
            {
                if (value["cost"] is String) continue;//We'll deal with you later (These are the ? costs)
                string cardname = (string)value["name"];
                if (cardname.EndsWith(" (token)")) { cardname = cardname[..^" (token)".Length]; }//Truly the most elegant solution. SarcasmError: maximum sarcasm value exceeded
                CardData data = new()
                {
                    name = (string)value["name"],
                    rarity = extraData[cardname]["Rarity"],
                    type = (string)value["type"],
                    cost = (int)(System.Int64)value["cost"],
                    tags = ParseTags((string)value["tag"]),
                    Class = (string)value["Class"],
                    expansion = (string)value["expansion"],
                    not_for_sale = (bool)value["not_for_sale"],
                    attack = extraData[cardname]["Attack"],
                    health = extraData[cardname]["Health"],
                    effect = extraData[cardname]["Effect"],
                    displayType = extraData[cardname]["Typ"],
                    scripts = Scriptpaths.ContainsKey(id) ? Scriptpaths[id] : new(),
                    names = Scriptpaths.ContainsKey(id) ? LoadNames(Scriptpaths[id]) : new()
                };
                /*if (((List<object>)value["token_list"]).Count != 0) // I doubt we'd be using tokenlists
                                {
                                    data.token_list = new();
                                    foreach (long item in (List<object>)value["token_list"])
                                    {
                                        data.token_list.Add((int)item);
                                    }
                                }*/
                CardDatabase.Add(id, data);
            }
            return CardDatabase;
        }

        public static HashSet<CardTag> ParseTags(string serializedTags)
        {
            HashSet<CardTag> tags = new();
            if (string.IsNullOrWhiteSpace(serializedTags)) return tags;

            foreach (string serializedTag in serializedTags.Split(','))
            {
                string trimmedTag = serializedTag.Trim();
                if (!Enum.TryParse(trimmedTag, true, out CardTag tag))
                    throw new FormatException($"Unknown card tag '{trimmedTag}'. Add it to {nameof(CardTag)} before loading card data.");
                tags.Add(tag);
            }

            return tags;
        }
        static List<string> LoadNames(List<string> paths)=> (from path in paths let resource = Resources.Load(path) where resource!=null select SanitizeToClassName(resource.name)).ToList();

        /// <summary>
        /// Sanitizes input into valid C# classname
        /// ChatGPTied
        /// </summary>
        /// <param name="input"></param>
        /// <returns>Sanitized input</returns>
        /// <exception cref="ArgumentException"></exception>
        public static string SanitizeToClassName(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                throw new ArgumentException("Input cannot be null or empty.");
            }
            var sanitized = new StringBuilder();

            // Ensure the first character is a letter or underscore
            if (!char.IsLetter(input[0]) && input[0] != '_')
            {
                sanitized.Append('_');
            }

            foreach (var ch in input)
            {
                // Allow letters, digits, and underscores
                if (char.IsLetterOrDigit(ch) || ch == '_')
                {
                    sanitized.Append(ch);
                }
                else
                {
                    sanitized.Append('_');  // Replace invalid characters with underscores
                }
            }

            // Ensure it does not start with a digit (if it's not already handled)
            if (char.IsDigit(sanitized[0]))
            {
                sanitized.Insert(0, '_');
            }

            // Return sanitized string (e.g., "MyClassName123")
            return sanitized.ToString();
        }




    }
}
