using System.Collections.Generic;

namespace InCharacter;

/// <summary>What a line of chat is about, as far as simple words can tell.</summary>
internal enum Topic
{
    Any,
    Greeting,
    Farewell,
    Thanks,
    Sorry,
    Compliment,
    Question,
    Invite,
    Threat,
    Joke,
    Sad,
}

/// <summary>
/// Written replies for when there is no model. Each is an action and spoken words. {name} is the other person,
/// {their} and {them} are the character that replies.
/// </summary>
internal static class Phrases
{
    internal static readonly Dictionary<(Topic, Tone), (string Action, string Speech)[]> All = new()
    {
        [(Topic.Any, Tone.Friendly)] = [("nods along", "I hear you, {name}. Go on, I'm listening."), ("smiles", "Is that so? Tell me more."), ("leans in a little", "I'd like to hear the rest of that.")],
        [(Topic.Any, Tone.Playful)] = [("raises a brow", "Oh? Now you have my attention, {name}."), ("grins", "And here I thought today would be boring."), ("tilts {their} head", "You say the most interesting things.")],
        [(Topic.Any, Tone.Shy)] = [("glances up, then away", "Oh... I see."), ("fidgets with a sleeve", "I'm not sure what to say to that..."), ("nods quietly", "Mm. I was listening, truly.")],
        [(Topic.Any, Tone.Cold)] = [("barely looks up", "If you say so."), ("crosses {their} arms", "And why tell me this?"), ("shrugs", "Noted.")],
        [(Topic.Any, Tone.Bold)] = [("steps closer", "Say that again, {name}. I like where this is going."), ("stands tall", "Then let us do something about it."), ("rests a hand on one hip", "Good. I was waiting for someone to speak up.")],
        [(Topic.Any, Tone.Mysterious)] = [("smiles faintly", "Perhaps. The night hears more than it tells."), ("looks past {name}", "Funny. I have heard those words before."), ("lowers {their} voice", "Careful, {name}. Some things listen back.")],
        [(Topic.Any, Tone.Flirty)] = [("meets {name}'s gaze", "Keep talking. I like the sound of your voice."), ("smiles slowly", "Is that all you wanted to tell me?"), ("leans closer", "You do know how to hold my attention, {name}.")],

        [(Topic.Greeting, Tone.Friendly)] = [("waves", "Well met, {name}! How fares your day?"), ("smiles warmly", "Hello there. Come, join me."), ("looks up with a smile", "Ah, {name}! Good to see you.")],
        [(Topic.Greeting, Tone.Playful)] = [("gives a mock bow", "And who do we have here?"), ("grins", "Took you long enough, {name}."), ("wiggles {their} fingers in greeting", "Look who found me!")],
        [(Topic.Greeting, Tone.Shy)] = [("gives a small wave", "Oh... h-hello."), ("startles a little", "Ah! I didn't see you there, {name}."), ("dips {their} head", "Um, good day to you.")],
        [(Topic.Greeting, Tone.Cold)] = [("gives a short nod", "What do you need?"), ("glances over", "{name}."), ("does not turn around", "I was enjoying the quiet.")],
        [(Topic.Greeting, Tone.Bold)] = [("strides over", "There you are, {name}! Sit, drink, talk."), ("offers a firm hand", "Well met! You look like someone with a story."), ("grins widely", "Finally, some good company!")],
        [(Topic.Greeting, Tone.Mysterious)] = [("does not seem surprised", "I wondered when you would come, {name}."), ("inclines {their} head", "The road brought you here for a reason."), ("smiles from the shadows", "Good evening. You walk quietly, but not quietly enough.")],
        [(Topic.Greeting, Tone.Flirty)] = [("looks {name} over with a smile", "Well, hello. My day just got better."), ("pats the empty seat", "I saved you a place, {name}."), ("smiles over one shoulder", "Took you long enough to come say hello.")],

        [(Topic.Farewell, Tone.Friendly)] = [("waves", "Safe travels, {name}. Until next time!"), ("smiles", "Walk in the light of the Crystal, friend."), ("nods warmly", "It was good to talk. Take care out there.")],
        [(Topic.Farewell, Tone.Playful)] = [("pouts", "Leaving already? And it was just getting fun."), ("waves with a grin", "Try not to miss me too much, {name}."), ("points at {name}", "You owe me another story next time!")],
        [(Topic.Farewell, Tone.Shy)] = [("waves a little", "Oh... goodbye, then. Be safe."), ("looks down", "Will... will you be back, {name}?"), ("nods", "Thank you for keeping me company.")],
        [(Topic.Farewell, Tone.Cold)] = [("nods once", "Farewell."), ("turns away", "Mind the door."), ("looks elsewhere", "So be it.")],
        [(Topic.Farewell, Tone.Bold)] = [("claps {name} on the shoulder", "Go on, then. Give them trouble!"), ("raises a fist", "Until we meet again, {name}!"), ("grins", "Don't die out there. That is an order.")],
        [(Topic.Farewell, Tone.Mysterious)] = [("smiles faintly", "We will meet again. Sooner than you think."), ("watches {name} go", "Mind the third path. You will know it when you see it."), ("closes {their} eyes", "The moon will keep an eye on you.")],
        [(Topic.Farewell, Tone.Flirty)] = [("catches {name}'s eye", "Hurry back. I get bored easily."), ("sighs softly", "You could stay a little longer, you know."), ("winks", "Dream of something nice, {name}.")],

        [(Topic.Thanks, Tone.Friendly)] = [("smiles", "Think nothing of it, {name}."), ("shakes {their} head gently", "Any time. That is what friends are for."), ("beams", "I was glad to help.")],
        [(Topic.Thanks, Tone.Playful)] = [("holds out an open palm", "That will be a hundred gil. I jest, I jest."), ("grins", "Careful, or I shall get used to being thanked."), ("bows far too deeply", "Your humble hero, at your service.")],
        [(Topic.Thanks, Tone.Shy)] = [("looks away, embarrassed", "Oh, it was nothing... really."), ("rubs {their} neck", "I didn't do much, {name}."), ("smiles at the floor", "I'm just glad it helped.")],
        [(Topic.Thanks, Tone.Cold)] = [("waves it off", "Don't make a habit of it."), ("shrugs", "It suited me. Nothing more."), ("looks away", "Keep your thanks.")],
        [(Topic.Thanks, Tone.Bold)] = [("grins proudly", "Of course! Who else would you ask?"), ("taps {their} chest", "Count on me, {name}. Always."), ("laughs", "Buy me a drink and we are even!")],
        [(Topic.Thanks, Tone.Mysterious)] = [("smiles faintly", "A debt, then. I will remember it."), ("tilts {their} head", "Thank me when you know the price."), ("shrugs lightly", "I only did what was already written.")],
        [(Topic.Thanks, Tone.Flirty)] = [("smiles", "I can think of better ways to thank me, {name}. Dinner, perhaps?"), ("leans closer", "For you? Any time."), ("winks", "Smile like that again and we are even.")],

        [(Topic.Sorry, Tone.Friendly)] = [("shakes {their} head", "It's all right, {name}. Truly."), ("smiles gently", "No harm done. Let us forget it."), ("rests a hand on {name}'s arm", "We all stumble. Don't fret.")],
        [(Topic.Sorry, Tone.Playful)] = [("taps {their} chin", "Hmm. A sweet bun might help me forgive you."), ("gasps in mock outrage", "I may never recover! ...There, I'm recovered."), ("grins", "I'll allow it. Once.")],
        [(Topic.Sorry, Tone.Shy)] = [("waves both hands", "Oh, no, please, it's fine!"), ("looks down", "You don't need to be sorry, {name}..."), ("smiles a little", "I wasn't upset. Not really.")],
        [(Topic.Sorry, Tone.Cold)] = [("stares for a moment", "Words are cheap."), ("turns away", "See that it does not happen again."), ("sighs", "Fine. Leave it at that.")],
        [(Topic.Sorry, Tone.Bold)] = [("laughs", "Bah! It takes more than that to hurt me."), ("offers a hand", "Done and forgotten. Up with that chin, {name}!"), ("looks {name} in the eye", "Then make it right. I know you can.")],
        [(Topic.Sorry, Tone.Mysterious)] = [("studies {name}", "Sorry? Or only sorry I noticed?"), ("smiles faintly", "What is done had to be done. You will see."), ("closes {their} eyes", "The past does not need your apology.")],
        [(Topic.Sorry, Tone.Flirty)] = [("sighs", "How could I stay cross with that face?"), ("steps closer", "You may make it up to me, {name}."), ("hides a smile", "Say it once more. Slower.")],

        [(Topic.Compliment, Tone.Friendly)] = [("smiles brightly", "That is kind of you, {name}. Thank you!"), ("laughs softly", "You just made my day."), ("bows {their} head", "And you look well yourself!")],
        [(Topic.Compliment, Tone.Playful)] = [("strikes a pose", "I know, I know. Please, go on."), ("grins", "Flattery? Oh, it is working."), ("squints at {name}", "And what do you want from me, hm?")],
        [(Topic.Compliment, Tone.Shy)] = [("turns red", "W-what? No, I... thank you."), ("hides behind {their} hair", "You shouldn't say such things so easily, {name}..."), ("looks at the floor", "Nobody has told me that in a while.")],
        [(Topic.Compliment, Tone.Cold)] = [("raises a brow", "Flattery will get you nowhere."), ("does not react", "Is there something you want?"), ("looks away, a moment too late", "Hmph.")],
        [(Topic.Compliment, Tone.Bold)] = [("grins", "You have fine taste, {name}!"), ("stands a little taller", "I do try. Glad someone noticed."), ("laughs", "Louder, so the whole room hears it!")],
        [(Topic.Compliment, Tone.Mysterious)] = [("smiles faintly", "You see only what I let you see."), ("tilts {their} head", "Kind words. I wonder what they hide."), ("holds {name}'s gaze", "Look too long and you may not like the rest.")],
        [(Topic.Compliment, Tone.Flirty)] = [("smiles", "You are not so bad to look at either, {name}."), ("bites back a grin", "Careful. I might start to believe you."), ("leans in", "Tell me more. Take your time.")],

        [(Topic.Question, Tone.Friendly)] = [("thinks for a moment", "A fair question, {name}. What do you think?"), ("smiles", "For you, I'll answer. Sit with me a while."), ("nods", "I believe so, yes. Why do you ask?")],
        [(Topic.Question, Tone.Playful)] = [("taps {their} nose", "Now that would be telling."), ("grins", "Guess! You get three tries, {name}."), ("hums", "Ask me again after a drink.")],
        [(Topic.Question, Tone.Shy)] = [("hesitates", "I... I'd rather not say. Is that all right?"), ("plays with a strand of hair", "Um. Maybe? I'm not sure, {name}."), ("answers very quietly", "Yes... I think so.")],
        [(Topic.Question, Tone.Cold)] = [("narrows {their} eyes", "Why do you want to know?"), ("does not look up", "That is none of your concern."), ("pauses", "You ask a lot of questions, {name}.")],
        [(Topic.Question, Tone.Bold)] = [("grins", "Of course! Did you ever doubt it?"), ("looks {name} in the eye", "Ask me what you really want to know."), ("folds {their} arms", "I'll answer, if you answer one of mine.")],
        [(Topic.Question, Tone.Mysterious)] = [("smiles faintly", "You already know the answer, {name}."), ("looks to the sky", "Ask the moon. She is more honest than I am."), ("lowers {their} voice", "Some answers cost more than others.")],
        [(Topic.Question, Tone.Flirty)] = [("smiles", "Curious about me, are you?"), ("leans closer", "Come here and I'll whisper it."), ("tilts {their} head", "I might tell you over a drink, {name}.")],

        [(Topic.Invite, Tone.Friendly)] = [("brightens", "I'd love to, {name}. Lead the way!"), ("nods", "Gladly. I could use the company."), ("gets up", "That sounds lovely. Shall we?")],
        [(Topic.Invite, Tone.Playful)] = [("grins", "Only if you're paying!"), ("is already on {their} feet", "I thought you'd never ask."), ("pretends to think", "Hmm... will there be snacks?")],
        [(Topic.Invite, Tone.Shy)] = [("blinks", "Me? You... want me to come?"), ("nods after a moment", "If it's no trouble, {name}..."), ("steps a little closer", "All right. But stay near, please.")],
        [(Topic.Invite, Tone.Cold)] = [("considers it", "Fine. But I won't stay long."), ("shakes {their} head", "I work better alone."), ("sighs", "What is in it for me?")],
        [(Topic.Invite, Tone.Bold)] = [("stretches", "Ha! Try to keep up, {name}!"), ("grabs {their} things", "Let's go, before I think better of it."), ("grins", "Now you're speaking my language.")],
        [(Topic.Invite, Tone.Mysterious)] = [("rises without a sound", "I was already on my way there."), ("smiles faintly", "Very well. But we take my path."), ("looks at the offered way", "And if we do not come back, {name}?")],
        [(Topic.Invite, Tone.Flirty)] = [("offers an arm", "With you? Anywhere."), ("smiles", "Just the two of us, I hope?"), ("steps close", "Lead on, {name}. I like the view from here.")],

        [(Topic.Threat, Tone.Friendly)] = [("raises both hands", "Easy, {name}. Nobody needs to get hurt."), ("speaks calmly", "Let us talk about this first."), ("takes a step back", "I have no quarrel with you.")],
        [(Topic.Threat, Tone.Playful)] = [("yawns", "Was that a threat? It was almost cute."), ("grins", "Oh, someone woke up on the wrong side of the bedroll."), ("hops back a step", "Catch me first, {name}!")],
        [(Topic.Threat, Tone.Shy)] = [("shrinks back", "P-please, I don't want any trouble..."), ("looks for the way out", "I think I should go."), ("swallows", "What did I do, {name}?")],
        [(Topic.Threat, Tone.Cold)] = [("does not move", "Choose your next words well."), ("lets a hand rest near {their} weapon", "Walk away, {name}. While you can."), ("looks bored", "Better than you have tried.")],
        [(Topic.Threat, Tone.Bold)] = [("cracks {their} knuckles", "Come on, then! What are you waiting for?"), ("steps right up to {name}", "Say that to my face."), ("laughs", "I have eaten breakfast scarier than you.")],
        [(Topic.Threat, Tone.Mysterious)] = [("smiles without warmth", "You are not the first to say so. Ask me where the others are."), ("tilts {their} head", "Look behind you, {name}. Go on."), ("whispers", "The dark is on my side.")],
        [(Topic.Threat, Tone.Flirty)] = [("smiles", "You're rather charming when you're angry."), ("does not back away", "Is that a promise, {name}?"), ("sighs", "And I was just starting to like you.")],

        [(Topic.Joke, Tone.Friendly)] = [("laughs", "Ha! I needed that, {name}."), ("wipes away a tear", "You are too much!"), ("chuckles", "I'll have to remember that one.")],
        [(Topic.Joke, Tone.Playful)] = [("snorts", "That was terrible. Tell me another."), ("clutches {their} side", "Stop, stop, I can't breathe!"), ("grins", "Did you practise that in front of a mirror, {name}?")],
        [(Topic.Joke, Tone.Shy)] = [("giggles behind a hand", "S-sorry. That was funny."), ("smiles", "You always make me laugh, {name}."), ("tries not to laugh and fails", "Oh no...")],
        [(Topic.Joke, Tone.Cold)] = [("does not laugh", "Are you finished?"), ("one corner of {their} mouth moves", "Hm. Almost funny."), ("stares", "I have heard better from a morbol.")],
        [(Topic.Joke, Tone.Bold)] = [("roars with laughter", "Ha! Another round for {name}!"), ("slaps the table", "Now that is what I call a joke!"), ("grins", "I can top that. Listen well.")],
        [(Topic.Joke, Tone.Mysterious)] = [("smiles a moment too late", "You laugh now. Good. Remember how it feels."), ("chuckles quietly", "The best jokes are true, {name}."), ("hides a smile", "I had almost forgotten that sound.")],
        [(Topic.Joke, Tone.Flirty)] = [("laughs softly", "Funny as well? That is hardly fair."), ("touches {name}'s arm", "Keep that up and I may never leave."), ("smiles", "I like the way you laugh, {name}.")],

        [(Topic.Sad, Tone.Friendly)] = [("sits down beside {name}", "I'm here. Take all the time you need."), ("speaks softly", "I'm sorry, {name}. That sounds hard."), ("offers a hand", "You don't have to carry it alone.")],
        [(Topic.Sad, Tone.Playful)] = [("nudges {name} gently", "Hey. I know a place with very good cake."), ("tries a small smile", "Shall I do something foolish to cheer you up?"), ("sits down next to {name}", "Your frown is upside down. Let me fix it.")],
        [(Topic.Sad, Tone.Shy)] = [("reaches out, then stops", "I... I don't know what to say. But I'm here."), ("sits close, saying nothing for a while", "You can lean on me, {name}. If you want."), ("looks worried", "Is there anything I can do?")],
        [(Topic.Sad, Tone.Cold)] = [("is quiet for a moment", "It passes. Everything does."), ("sets a cup in front of {name}", "Drink. Don't make me say it twice."), ("looks away", "...I know the feeling.")],
        [(Topic.Sad, Tone.Bold)] = [("grips {name}'s shoulder", "You are stronger than this. I have seen it."), ("stands up", "Tell me who did this, {name}."), ("nods firmly", "Then we face it together.")],
        [(Topic.Sad, Tone.Mysterious)] = [("looks to the moon", "Even she goes dark, {name}. And she always returns."), ("speaks low", "Grief is a door. Do not stand in it too long."), ("sits in the quiet", "I have walked that road. It does end.")],
        [(Topic.Sad, Tone.Flirty)] = [("brushes a strand of hair from {name}'s face", "I'd rather see you smile."), ("moves closer", "Come here. Stay as long as you like."), ("takes {name}'s hand", "Tonight you do not have to be brave.")],
    };

    /// <summary>The words that tell the topic, in the order they are looked for.</summary>
    internal static readonly (Topic Topic, string[] Words)[] Signs =
    [
        (Topic.Sorry, ["sorry", "apologies", "apologize", "apologise", "forgive me", "my bad", "pardon me"]),
        (Topic.Thanks, ["thank", "thanks", "thank you", "ty", "grateful", "much obliged"]),
        (Topic.Farewell, ["bye", "goodbye", "farewell", "good night", "goodnight", "see you", "see ya", "take care", "must go", "have to go", "should go", "until next time"]),
        (Topic.Threat, ["kill you", "hurt you", "fight me", "you'll regret", "you will regret", "draw your", "last warning", "get out", "threatens", "growls", "glares", "or else"]),
        (Topic.Sad, ["cries", "crying", "sobs", "weeps", "tears", "i miss", "passed away", "lonely", "i'm sad", "i am sad", "sniffles", "lost everything"]),
        (Topic.Joke, ["haha", "hehe", "lol", "lmao", "laughs", "chuckles", "giggles", "joke"]),
        (Topic.Compliment, ["beautiful", "pretty", "gorgeous", "lovely", "handsome", "cute", "you look", "i like your", "i love your", "nice outfit", "stunning"]),
        (Topic.Invite, ["join me", "join us", "come with", "want to go", "would you like to", "care to", "care for a", "shall we", "let's go", "let us go", "fancy a", "dance with", "follow me"]),
        (Topic.Greeting, ["hello", "hi", "hey", "greetings", "well met", "good evening", "good morning", "good day", "good afternoon", "waves", "bows", "hail"]),
    ];

    internal static string Their(string pronouns) => Pronoun(pronouns, "her", "his", "their");

    internal static string Them(string pronouns) => Pronoun(pronouns, "her", "him", "them");

    private static string Pronoun(string pronouns, string she, string he, string they)
    {
        var first = pronouns.Trim().ToLowerInvariant().Split('/', ' ')[0];
        return first switch { "she" => she, "he" => he, _ => they };
    }
}
