using System.Collections.Generic;

namespace Ironhorse.Game
{
    /// <summary>What the characters say when each story chapter opens and when it is finished (rules in Core/Stories.cs).</summary>
    public static class StorySeasonLines
    {
        static StoryLine L(string who, string text) { return new StoryLine(who, text); }

        public static readonly Dictionary<string, (StoryLine[] pitch, StoryLine[] finale)> All = new Dictionary<string, (StoryLine[], StoryLine[])>
        {
            // ---------------------------------------------------------------- The Long White
            ["whiteout1"] = (new[]
            {
                L("mags", "Name's Mags Tull. I run snow crews, and you've got more snow than crew."),
                L("hank", "The night mail went into a drift past the loop. Forty souls aboard, and the stove's going out."),
                L("mags", "Shovels won't do it. Melt the ice off the rails, then dig. Your thaw works can cook salt and coal into grit."),
                L("hank", "Every train coming home can carry rock salt. Tell me how much and I'll load the wagons."),
            }, new[]
            {
                L("mags", "She's out! Forty passengers, one goat, and nobody lost a toe."),
                L("hank", "The conductor kissed the platform. Then he kissed me. We won't speak of it."),
            }),
            ["whiteout2"] = (new[]
            {
                L("amos", "Doctor Reed. I have eleven patients west of the river and a road made of glass."),
                L("mags", "A horse broke through on it this morning. The horse is fine. The horse is furious."),
                L("amos", "Grit the hill and I can reach them by dark. Without it I'm a man in a good coat, sitting still."),
            }, new[]
            {
                L("amos", "Eleven visits, eleven patients on the mend. One of them is a brand new citizen of {town}."),
                L("mags", "They named her Blizzard. I tried to talk them out of it."),
            }),
            ["whiteout3"] = (new[]
            {
                L("mags", "See the ridge? Three farms up there hang a lantern every night. Last night, no lanterns."),
                L("hank", "That's the Hollis place, and the widow Crane. They'd have used their last oil by now."),
                L("mags", "We go up with relief crates. Food, blankets, oil. If the lanterns come back, we did it right."),
            }, new[]
            {
                L("hank", "There. One. Two. Three lanterns on the ridge."),
                L("mags", "Widow Crane sent down a pie. Hard as a brick. Best pie I ever had."),
            }),
            ["whiteout4"] = (new[]
            {
                L("amos", "The wire from Fort Calder is one word long. Fever."),
                L("hank", "The medicine's right here in the yard. The switches it has to roll over are frozen solid."),
                L("amos", "Then thaw them with hot brine, and quickly. I'll ride with the crates myself."),
            }, new[]
            {
                L("amos", "The fever broke on the second night. The fort will keep every man."),
                L("hank", "Colonel wants to know who thawed twelve switches in one evening. I told him it was the railroad."),
            }),
            ["whiteout5"] = (new[]
            {
                L("mags", "Everything so far was practice. That up there is the pass."),
                L("cyrus", "Closed until April, I'm told. My syndicate will gladly carry your customers around it. For a fee."),
                L("mags", "Mister, I was opening that pass when you were still afraid of the dark."),
                L("hank", "Grit, crates, brine, salt. The lot. We're going over the top."),
            }, new[]
            {
                L("mags", "First train over the pass, four months early. I rode on the plow and hollered the whole way."),
                L("amos", "No one in the valley was left behind. I've waited a whole career to write that sentence."),
                L("mags", "Snow melts and I move on. But if it ever comes back this hard, you wire for Mags Tull."),
            }),

            // ---------------------------------------------------------------- The Grand Exposition
            ["expo1"] = (new[]
            {
                L("zora", "Darling! Zora Bellamy, of Bellamy's Grand Exposition. Forty acts, two elephants, no tents."),
                L("hank", "How does a person lose a tent?"),
                L("zora", "A gust in Rattlesnake Gulch. Magnificent, really. They may be in the next state by now."),
                L("zora", "Your workshop has canvas and timber. Sew me a big top and this valley will never be dull again."),
            }, new[]
            {
                L("zora", "Look at her go up! Red and white against all that blue. I may weep. I am weeping."),
                L("hank", "The elephants helped with the ropes. Better workers than half my crew."),
            }),
            ["expo2"] = (new[]
            {
                L("otto", "Otto Lindqvist, aeronaut. Before one flies, one should eat. I have counted the bakeries. There is one."),
                L("clara", "Ten thousand tickets are sold and we can feed perhaps four hundred."),
                L("otto", "Shade for the tables, grain for the ovens. A hungry crowd looks down at its feet, never up at balloons."),
            }, new[]
            {
                L("otto", "I have eaten nine pretzels. For testing. They pass."),
                L("clara", "The bakers sold out by noon and the queue was singing."),
            }),
            ["expo3"] = (new[]
            {
                L("zora", "A fair without a midway is a field with opinions. I want lights. Games. Things on sticks."),
                L("hank", "What sort of things?"),
                L("zora", "All things, Hank. Bring me stalls, and I'll find the sticks."),
            }, new[]
            {
                L("zora", "Listen to that. Four hundred children, and every one of them wants one more go."),
                L("hank", "I won a stuffed bear. I'm told there's no returning it."),
            }),
            ["expo4"] = (new[]
            {
                L("otto", "Today we discuss balloons. The poster says balloons. I own one balloon."),
                L("clara", "You printed the poster, Otto."),
                L("otto", "I am an optimist. That is how one ends up in a balloon. The workshop can sew the second."),
            }, new[]
            {
                L("otto", "Two balloons! From up there your railroad is a silver thread and everyone waves."),
                L("clara", "He's asked me to go up tomorrow. I've checked every rope. Twice."),
            }),
            ["expo5"] = (new[]
            {
                L("zora", "Opening night. The governor has the front row, and look who bought the row behind."),
                L("cyrus", "I wouldn't miss it. I do so enjoy watching things collapse."),
                L("zora", "Then you'll be terribly bored. Tents, stalls, balloons, everything we have. Curtain at eight!"),
            }, new[]
            {
                L("zora", "Three encores. The governor danced on a table. It was, I promise you, a very sturdy table."),
                L("otto", "Mister Blackwell stayed to the end. I saw him clap. Once, but I saw it."),
                L("zora", "We're off to the coast, my loves. Keep the carousel. A town should have a carousel."),
            }),

            // ---------------------------------------------------------------- High Water
            ["highwater1"] = (new[]
            {
                L("joss", "Joss Harlan, levees. That's the river talking. Hear it? It's not saying anything nice."),
                L("clara", "It rose two feet since breakfast. The west bank is seeping."),
                L("joss", "A levee's like a mule. Lean on it hard and early. Get me clay, and burn it into brick."),
            }, new[]
            {
                L("joss", "She held. She groaned like my uncle Pete, but she held."),
                L("clara", "The gauge stopped a hand's width below the top. I'd like that not to happen again."),
            }),
            ["highwater2"] = (new[]
            {
                L("ines", "Captain Inés Calderón. My ferry just sailed down your north road. Straight down the middle."),
                L("hank", "That road's supposed to be dirt."),
                L("ines", "It's river now. Brick the culvert so the water has somewhere better to be."),
            }, new[]
            {
                L("ines", "The road is a road again. I found a trout in the ditch. We looked at each other. It was awkward."),
                L("hank", "Wagons are rolling north. Wet ones, but rolling."),
            }),
            ["highwater3"] = (new[]
            {
                L("ines", "Low Street is under to the windowsills. Thirty families on their roofs, and my ferry draws too much water."),
                L("joss", "You want small boats. Flat ones a kid could row."),
                L("ines", "The works can build skiffs. I have sixty pairs of hands and nothing for them to row."),
            }, new[]
            {
                L("ines", "Everyone is off the roofs. Everyone. One man wouldn't leave without his piano, so we came back for it."),
                L("joss", "Took nine of us. He played the whole way across."),
            }),
            ["highwater4"] = (new[]
            {
                L("joss", "Two hundred folks on the levee tonight, passing sandbags in the dark. You know what they're eating? Rain."),
                L("hank", "A shovel runs on stew. Always has."),
                L("joss", "Hot crocks, then. Enough for the whole line. I'll carry them down myself."),
            }, new[]
            {
                L("joss", "Two hundred bowls and not a drop left. Then they moved a thousand bags before sunup."),
                L("hank", "Someone started a song around three in the morning. It had verses I can't repeat."),
            }),
            ["highwater5"] = (new[]
            {
                L("ines", "The crest comes tonight. Highest water since anyone started counting."),
                L("cyrus", "The Syndicate would buy the low ground, you know. As it stands. Before morning."),
                L("ines", "Sir, the only thing going under tonight is your offer."),
                L("joss", "Bricks on the wall, boats in the water, stew on the fire. Everybody lean."),
            }, new[]
            {
                L("ines", "It turned at four in the morning. I watched it stop, think about it, and go down."),
                L("joss", "Not one house lost. Not one. I might sit down now, if that's all right."),
                L("ines", "The river will remember this town. So will I."),
            }),

            // ---------------------------------------------------------------- The Bone Rush
            ["bonerush1"] = (new[]
            {
                L("wren", "Professor Wren Adeyemi. Forgive the dust. Would you hold this? Careful. It's seventy million years old."),
                L("hank", "That's a tooth. That's a tooth as long as my hand."),
                L("wren", "And it was still in the jaw. The flood opened the canyon like a book. I need plaster before the rain closes it."),
            }, new[]
            {
                L("wren", "The jaw is out in one piece. I have been digging for twenty years. I have never seen one smile like that."),
                L("hank", "I'd call that something other than a smile, Professor."),
            }),
            ["bonerush2"] = (new[]
            {
                L("tobias", "Tobias Quill, Territory Gazette! Is it true? Is it large? How do you spell it?"),
                L("wren", "Yes. Very. And we haven't named her yet."),
                L("tobias", "My editor wants proof, and the bank wants proof before it pays for a dig. Get those ribs out where I can draw them."),
            }, new[]
            {
                L("tobias", "Front page! Above the fold! They cut the mayor's speech to make room for her hip."),
                L("wren", "The bank paid in full. And eleven people have written to ask if she bites."),
            }),
            ["bonerush3"] = (new[]
            {
                L("wren", "We have a problem. She has one leg."),
                L("tobias", "Could she have hopped?"),
                L("wren", "She could not. There are footprints up the valley, and where she fell the flood carried the rest. Cast the prints and we follow them."),
            }, new[]
            {
                L("wren", "Forty paces past the last print, under a juniper. Her other leg, as if she'd just set it down."),
                L("tobias", "I've named the juniper. It's getting its own column."),
            }),
            ["bonerush4"] = (new[]
            {
                L("tobias", "Someone moved the survey stakes in the night. The skull is suddenly on Syndicate land."),
                L("cyrus", "How very careless of the wind. My men will be along at noon to collect my property."),
                L("wren", "Then at noon they may collect a hole. Museum crates, please. All of them. Tonight."),
            }, new[]
            {
                L("tobias", "Noon. Twelve riders, one large hole, and a very polite note from the Professor."),
                L("wren", "I wrote that the exhibit opens soon, and that children under ten go free."),
            }),
            ["bonerush5"] = (new[]
            {
                L("wren", "Every bone is home. Now the hard part. She hasn't stood up in seventy million years."),
                L("tobias", "They're coming from the coast to see it. There isn't a hotel bed left in {town}."),
                L("wren", "Then let's not keep her waiting."),
            }, new[]
            {
                L("wren", "Look at her. She looks as if she's heard something, just over the hill."),
                L("tobias", "A little girl asked what her name was. The Professor said, you tell me. So she's Dusty."),
                L("wren", "Queen of the valley, and named after a locomotive. I couldn't have done better."),
            }),
        };
    }
}
