# InCharacter

A Dalamud plugin that reads the chat and offers roleplay replies in the voice of your character.

- `/incharacter` opens the window. Click a line in the chat, then **Suggest replies**. Each reply has another mood.
- Clicking a reply puts it in the box below, where you can change it. Nothing is sent until you press **Send**.
- `/incharacter settings` opens the settings: who your character is, how replies are written and which channels are read.

Replies come from one of five places:

| Source | Quality | Cost | Where the chat goes |
| --- | --- | --- | --- |
| Built-in phrases | Simple, English only | Free | Stays on your PC |
| Model on this PC | Depends on the model | Free | Stays on your PC, unless you enter another computer's address |
| Claude | Best | Paid, with your own API key | Sent to Anthropic, with first names only |
| DeepSeek V4.1 Flash | Good | Paid, with your own API key, but very cheap | Sent to DeepSeek in China, with first names only |
| Token Harbor | Depends on the model | Paid or free, with your own API key | Sent to Token Harbor and the company that runs the model, with first names only |

A model on your PC needs [Ollama](https://ollama.com) or [LM Studio](https://lmstudio.ai) running.

Chat is only kept in memory and is gone when the game closes. API keys are stored encrypted for your Windows account.

Build with the .NET 10 SDK: `dotnet build -c Release`. The result is `bin/Release/InCharacter/latest.zip`.
