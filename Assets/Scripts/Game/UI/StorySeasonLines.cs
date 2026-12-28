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
                L("amos", "The pump froze at midnight. The school stove lasted until one."),
                L("hank", "So the school's shut?"),
                L("amos", "The school is shut, forty children are at my surgery, and one of them has found my skeleton."),
                L("mags", "Coal for the pump house, grit for the path. Then everybody gets their skeleton back."),
            }, new[]
            {
                L("amos", "Water in the pump, smoke in the chimney. The children are back at their desks. Most of them."),
                L("mags", "Two are on my snow crew now. They're better than Hank."),
            }),
            ["whiteout3"] = (new[]
            {
                L("amos", "Doctor Reed. I have eleven patients west of the river and a road made of glass."),
                L("mags", "A horse broke through on it this morning. The horse is fine. The horse is furious."),
                L("amos", "Grit the hill and I can reach them by dark. Without it I'm a man in a good coat, sitting still."),
            }, new[]
            {
                L("amos", "Eleven visits, eleven patients on the mend. One of them is a brand new citizen of {town}."),
                L("mags", "They named her Blizzard. I tried to talk them out of it."),
            }),
            ["whiteout4"] = (new[]
            {
                L("mags", "See the ridge? Three farms up there hang a lantern every night. Last night, no lanterns."),
                L("hank", "That's the Hollis place, and the widow Crane. They'd have used their last oil by now."),
                L("mags", "We go up with relief crates. Food, blankets, oil. If the lanterns come back, we did it right."),
            }, new[]
            {
                L("hank", "There. One. Two. Three lanterns on the ridge."),
                L("mags", "Widow Crane sent down a pie. Hard as a brick. Best pie I ever had."),
            }),
            ["whiteout5"] = (new[]
            {
                L("mags", "The Dawson herd went up Box Canyon to get out of the wind. Then the wind filled in the door."),
                L("hank", "How do you lose two hundred cattle in white snow? They're brown."),
                L("mags", "Not anymore. The drovers are walking them in circles so they don't freeze. Those men need supper, and then a road."),
            }, new[]
            {
                L("mags", "Every head came out. Single file, like they'd paid for tickets."),
                L("hank", "One of them followed me to the depot. I've stopped arguing with her."),
            }),
            ["whiteout6"] = (new[]
            {
                L("amos", "The wire went quiet at noon. Ice as thick as my arm, and nine poles down."),
                L("clara", "If a farm needs help, we won't hear about it until spring."),
                L("amos", "Then we put the wire back. Grit for the pole road, and something hot for whoever climbs."),
            }, new[]
            {
                L("clara", "The first message through was from the Hollis place. It said, about time."),
                L("amos", "The second was a recipe. I believe we may call the valley connected."),
            }),
            ["whiteout7"] = (new[]
            {
                L("amos", "The wire from Fort Calder is one word long. Fever."),
                L("hank", "The medicine's right here in the yard. The switches it has to roll over are frozen solid."),
                L("amos", "Then thaw them with hot brine, and quickly. I'll ride with the crates myself."),
            }, new[]
            {
                L("amos", "The fever broke on the second night. The fort will keep every man."),
                L("hank", "Colonel wants to know who thawed twelve switches in one evening. I told him it was the railroad."),
            }),
            ["whiteout8"] = (new[]
            {
                L("mags", "School train's stopped in the cut. Nineteen children and Miss Abernathy. They've got a stove, a banjo and half a ham."),
                L("hank", "That's a better winter than I'm having."),
                L("mags", "The ham runs out tonight, Hank. Brine for the rails, crates for the children. Move."),
            }, new[]
            {
                L("mags", "They were singing when we dug through. Loud, too. Took them a minute to notice they'd been rescued."),
                L("hank", "Miss Abernathy gave out no homework for the whole of today. They carried her off the train."),
            }),
            ["whiteout9"] = (new[]
            {
                L("mags", "There she is. Last drift before the pass. I measured her. She's taller than your depot."),
                L("cyrus", "Do be careful. It would be a shame if your little railroad were buried a week before the finish."),
                L("mags", "He's right about one thing. It's a week. So salt, brine and every shovel you've got."),
            }, new[]
            {
                L("mags", "She came down like a curtain. And behind the curtain, that's the pass."),
                L("hank", "I can see the rails going up. I'd forgotten what color rails are."),
            }),
            ["whiteout10"] = (new[]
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
                L("zora", "Darling, a small matter. The elephants have reached your bridge and they have opinions about it."),
                L("hank", "It holds a forty ton engine."),
                L("zora", "I told them. Beatrice wishes to see a drawing. Until she's satisfied, they need a tent, coal for the stove and a great many carrots."),
            }, new[]
            {
                L("zora", "She put one foot on it. She thought about her life. Then she ran across, and so did everyone in front of her."),
                L("hank", "The bridge is fine. I may need to sit down."),
            }),
            ["expo3"] = (new[]
            {
                L("otto", "Otto Lindqvist, aeronaut. Before one flies, one should eat. I have counted the bakeries. There is one."),
                L("clara", "Ten thousand tickets are sold and we can feed perhaps four hundred."),
                L("otto", "Shade for the tables, grain for the ovens. A hungry crowd looks down at its feet, never up at balloons."),
            }, new[]
            {
                L("otto", "I have eaten nine pretzels. For testing. They pass."),
                L("clara", "The bakers sold out by noon and the queue was singing."),
            }),
            ["expo4"] = (new[]
            {
                L("zora", "A fair without a midway is a field with opinions. I want lights. Games. Things on sticks."),
                L("hank", "What sort of things?"),
                L("zora", "All things, Hank. Bring me stalls, and I'll find the sticks."),
            }, new[]
            {
                L("zora", "Listen to that. Four hundred children, and every one of them wants one more go."),
                L("hank", "I won a stuffed bear. I'm told there's no returning it."),
            }),
            ["expo5"] = (new[]
            {
                L("otto", "The carousel is here. Thirty-one horses, four hundred bolts, and a note that says good luck."),
                L("clara", "There are thirty-two saddles, Otto."),
                L("otto", "Then somewhere there is a horse without one of us. Tents for the workshop, stalls for the tickets. We begin."),
            }, new[]
            {
                L("otto", "It turns! It plays a waltz! It plays it slightly too fast, but the horses do not mind."),
                L("clara", "The thirty-second saddle was for the bench. I solved it at two in the morning and told nobody until now."),
            }),
            ["expo6"] = (new[]
            {
                L("zora", "Posters are paper. A parade is a promise. I want wagons, flags, a band, and Hank in a hat."),
                L("hank", "I've already got a hat."),
                L("zora", "A tall hat, my love. Sew the wagon covers and feed the trombones. We march down Main Street."),
            }, new[]
            {
                L("zora", "They followed us! All the way from the bank to the fairground. The barber came with a customer still in his apron."),
                L("hank", "I kept the hat."),
            }),
            ["expo7"] = (new[]
            {
                L("otto", "Today we discuss balloons. The poster says balloons. I own one balloon."),
                L("clara", "You printed the poster, Otto."),
                L("otto", "I am an optimist. That is how one ends up in a balloon. The workshop can sew the second."),
            }, new[]
            {
                L("otto", "Two balloons! From up there your railroad is a silver thread and everyone waves."),
                L("clara", "He's asked me to go up tomorrow. I've checked every rope. Twice."),
            }),
            ["expo8"] = (new[]
            {
                L("otto", "A fact about gas balloons. They do not enjoy rain. A second fact. It is raining."),
                L("zora", "Nobody has gone home, though. Look at them, under every plank and tablecloth."),
                L("otto", "Then we rehearse in the wet. Cover what must stay dry. The rest of us will be brave."),
            }, new[]
            {
                L("otto", "The rain stopped during my speech. I should like that recorded."),
                L("zora", "The whole cast stood in the mud and took a bow. To nobody. It was the finest thing I ever saw."),
            }),
            ["expo9"] = (new[]
            {
                L("cyrus", "You'll have seen my posters. The Blackwell Exposition. Larger, nearer the road, and opening one day before yours."),
                L("zora", "He has hired away my sword swallower."),
                L("clara", "He's also copied our map. He's put his main gate in the duck pond."),
                L("zora", "Oh, let him open first, then. Stalls, balloons, a gate you can see from the hills. Let people choose."),
            }, new[]
            {
                L("zora", "His sword swallower is back. He says the ducks were unbearable."),
                L("clara", "Eleven people went to the other fair. Nine were looking for ours."),
            }),
            ["expo10"] = (new[]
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
                L("ines", "The post office is an island. The postmaster is on the roof with the mail, sorting it."),
                L("hank", "He's still sorting it?"),
                L("ines", "Alphabetically. He says the mail does not stop, so I would like to bring him some steps to stand on."),
            }, new[]
            {
                L("ines", "Every letter was delivered by boat, one day late. He has written to each person to apologize."),
                L("hank", "I got two letters. One was the apology for the other."),
            }),
            ["highwater3"] = (new[]
            {
                L("ines", "Captain Inés Calderón. My ferry just sailed down your north road. Straight down the middle."),
                L("hank", "That road's supposed to be dirt."),
                L("ines", "It's river now. Brick the culvert so the water has somewhere better to be."),
            }, new[]
            {
                L("ines", "The road is a road again. I found a trout in the ditch. We looked at each other. It was awkward."),
                L("hank", "Wagons are rolling north. Wet ones, but rolling."),
            }),
            ["highwater4"] = (new[]
            {
                L("ines", "Low Street is under to the windowsills. Thirty families on their roofs, and my ferry draws too much water."),
                L("joss", "You want small boats. Flat ones a kid could row."),
                L("ines", "The works can build skiffs. I have sixty pairs of hands and nothing for them to row."),
            }, new[]
            {
                L("ines", "Everyone is off the roofs. Everyone. One man wouldn't leave without his piano, so we came back for it."),
                L("joss", "Took nine of us. He played the whole way across."),
            }),
            ["highwater5"] = (new[]
            {
                L("joss", "That barn's got next year in it. All the seed corn for forty farms. And there's a wet line on the door that wasn't there at noon."),
                L("clara", "At this rate it reaches the first sacks by morning."),
                L("joss", "Brick up the door, boats to the loft window, and we pass it out one sack at a time."),
            }, new[]
            {
                L("joss", "Eleven hundred sacks. Dry as a sermon. I counted, because I couldn't sleep."),
                L("clara", "Forty farms will plant in spring. I looked at the wet line again. It's well above the first shelf."),
            }),
            ["highwater6"] = (new[]
            {
                L("ines", "Sixty tons of coal barge just waved at me. It should not be able to do that."),
                L("joss", "Where's she headed?"),
                L("ines", "Downstream, sideways, straight for your railroad bridge. Give me skiffs and rope and a very stubborn pier."),
            }, new[]
            {
                L("ines", "We put a line on her forty yards from the bridge. The rope sang. I think I sang too."),
                L("joss", "She's tied to three oaks and my best wagon. If that barge leaves again, the wagon's going with it."),
            }),
            ["highwater7"] = (new[]
            {
                L("joss", "Two hundred folks on the levee tonight, passing sandbags in the dark. You know what they're eating? Rain."),
                L("hank", "A shovel runs on stew. Always has."),
                L("joss", "Hot crocks, then. Enough for the whole line. I'll carry them down myself."),
            }, new[]
            {
                L("joss", "Two hundred bowls and not a drop left. Then they moved a thousand bags before sunup."),
                L("hank", "Someone started a song around three in the morning. It had verses I can't repeat."),
            }),
            ["highwater8"] = (new[]
            {
                L("ines", "The school is on a hill. The hill is now an island. Twenty-six children voted to stay there."),
                L("hank", "They voted?"),
                L("ines", "Nineteen to seven. They have a flag. I need hot crocks and boats, and somebody they will listen to."),
            }, new[]
            {
                L("ines", "I offered a ride in the captain's boat. The island surrendered at once."),
                L("hank", "I've seen the flag. It's a good flag. It's got a trout on it."),
            }),
            ["highwater9"] = (new[]
            {
                L("joss", "From here on, it's waiting. That's the hard part. A wall fails where nobody's looking."),
                L("clara", "So we look. Every ten yards, all night, in pairs."),
                L("joss", "That's cold work. Boats on the line, clay by the pile, and lamps enough that I can see every inch of her."),
            }, new[]
            {
                L("joss", "Three in the morning, little Sam Ortiz heard a trickle. Nobody else did. We had it plugged by five past."),
                L("clara", "He's nine. He's asked to be paid in pie. We've agreed on terms."),
            }),
            ["highwater10"] = (new[]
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
                L("tobias", "It rained on Tuesday. On Wednesday there was one skeleton. On Thursday there are four. I want to know how rain does that."),
                L("wren", "The rain moves the earth, Mister Quill, and the earth keeps secrets badly. We have to cover them today."),
                L("hank", "Plaster and timber. I'm learning."),
            }, new[]
            {
                L("wren", "Four of them, side by side. I believe she had a family."),
                L("tobias", "I had to put the notebook down for a minute. Don't print that. I'm the one who prints things."),
            }),
            ["bonerush3"] = (new[]
            {
                L("tobias", "Tobias Quill, Territory Gazette! Is it true? Is it large? How do you spell it?"),
                L("wren", "Yes. Very. And we haven't named her yet."),
                L("tobias", "My editor wants proof, and the bank wants proof before it pays for a dig. Get those ribs out where I can draw them."),
            }, new[]
            {
                L("tobias", "Front page! Above the fold! They cut the mayor's speech to make room for her hip."),
                L("wren", "The bank paid in full. And eleven people have written to ask if she bites."),
            }),
            ["bonerush4"] = (new[]
            {
                L("wren", "We have a problem. She has one leg."),
                L("tobias", "Could she have hopped?"),
                L("wren", "She could not. There are footprints up the valley, and where she fell the flood carried the rest. Cast the prints and we follow them."),
            }, new[]
            {
                L("wren", "Forty paces past the last print, under a juniper. Her other leg, as if she'd just set it down."),
                L("tobias", "I've named the juniper. It's getting its own column."),
            }),
            ["bonerush5"] = (new[]
            {
                L("tobias", "A letter from Doctor Peabody Finch, of the Eastern Museum. He says our queen is, and I quote, a cow."),
                L("wren", "Doctor Finch once labeled an umbrella as a bat."),
                L("tobias", "He's coming here to say it in person. With forty reporters. Send him a cast he can't argue with."),
            }, new[]
            {
                L("tobias", "He stood in front of her for one full minute. Then he took his hat off."),
                L("wren", "He has asked to stay and help. He is very good with a brush, and we do not mention the cow."),
            }),
            ["bonerush6"] = (new[]
            {
                L("wren", "Come quietly. Eleven round stones in a ring. Tell me what you see."),
                L("hank", "Eleven round stones."),
                L("wren", "They are eggs, Hank. She came back to this same spot every year. I need casts, plaster, and nobody sneezing."),
            }, new[]
            {
                L("wren", "All eleven, whole. One had started to crack. Seventy million years ago, somebody was almost here."),
                L("hank", "I've been walking on my toes since Tuesday. My wife asked if I was ill."),
            }),
            ["bonerush7"] = (new[]
            {
                L("tobias", "Someone moved the survey stakes in the night. The skull is suddenly on Syndicate land."),
                L("cyrus", "How very careless of the wind. My men will be along at noon to collect my property."),
                L("wren", "Then at noon they may collect a hole. Museum crates, please. All of them. Tonight."),
            }, new[]
            {
                L("tobias", "Noon. Twelve riders, one large hole, and a very polite note from the Professor."),
                L("wren", "I wrote that the exhibit opens soon, and that children under ten go free."),
            }),
            ["bonerush8"] = (new[]
            {
                L("wren", "The railroad is on that side. The queen is on this side. Between them, I notice, is a canyon."),
                L("clara", "It's ninety feet across. She's sixty feet long and mustn't bend."),
                L("wren", "Crates, then. The strongest you have ever built. And I will be walking underneath, holding my breath."),
            }, new[]
            {
                L("clara", "The rope moved four inches in the middle. I'd allowed for six."),
                L("wren", "She has flown, Clara. She waited seventy million years, and today she flew."),
            }),
            ["bonerush9"] = (new[]
            {
                L("tobias", "I bought a Syndicate man a drink. He says forty riders will stop our train tomorrow at midnight."),
                L("cyrus", "I have no idea what he means. I'm merely fond of trains. And of midnight."),
                L("wren", "Then we shall send him a train, Mister Quill. A lovely long one, full of plaster cows."),
            }, new[]
            {
                L("tobias", "They opened thirty crates by lantern light. Thirty cows. The queen left at noon, on the milk train."),
                L("wren", "Doctor Finch made the cows himself. He says it is the best work he has ever done."),
            }),
            ["bonerush10"] = (new[]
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
