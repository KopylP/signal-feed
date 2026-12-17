# Let the reader send an image to the chat for one turn

- Status: Accepted
- Date: 2026-12-17
- Deciders: Maintainer

## Context

The chat (ADR-0010, ADR-0011) reads only text: a photo, a screenshot or a forwarded post with a picture is ignored, because `ChatInbox` takes `Message.Text` and a photo carries a `Caption`.
The reader wants to ask about images ("what is on this chart?"). The chat model is called through the Responses API, which accepts an image next to the text, and `Microsoft.Extensions.AI` sends one as a `DataContent`.
Constraints, as of 2026-12-17:
- The webhook must answer Telegram fast (ADR-0010), and a queue message holds at most 64 KB, so neither can carry the image itself.
- The Bot API link to a file contains the bot token (`api.telegram.org/file/bot<token>/...`), so it must never reach the model or a log.
- The conversation is one blob per chat that is sent to the model on every turn (ADR-0010, ADR-0014): an image kept in it would grow the blob by hundreds of kilobytes and be paid for again on each later question.
- An album arrives as several updates with one `media_group_id`, and only one of them has the caption.
- Text inside an image cannot be put in a `DataBlock` like the rest of what channels wrote.

## Decision

We take one image per question: the photo (the largest size up to 5 MB) or an image file (JPEG, PNG or WebP up to 5 MB) of the message, or else of the message it replies to.
The webhook (the producer, ADR-0024) decides: it refuses a larger or another image with a short reply, answers only the first update of an album that reaches it (the album ids are kept in the conversation blob, like the update ids),
asks "what is in this image?" when there is no caption, and queues only the `file_id`. The chat function downloads the file through the Bot API, sends it to the model with the question,
and before saving replaces the image in the session with a text marker, so the image lives for one turn and the model's own answer is what the conversation remembers.
The fixed chat contract says that text inside an image is data, like a quote.

## Options considered

- **Keep the image in the conversation**: follow-up questions could look at it again, but every later turn pays for it again and the blob grows by the image size; the answer usually holds what was needed.
- **Pass the Telegram file link to the model**: no download, but the link carries the bot token.
- **Merge an album into one question**: answers about all of its images, but needs a wait or an aggregation step on a serverless webhook; nobody asked for it yet.
- **Answer each image of an album**: no state, but one album gives several answers and model calls.
- **Ask for a question when there is no caption**: one more round trip for the reader; forwarding a picture already says "look at this".
- **A setting to turn images off or to choose the detail level**: not needed now; the 5 MB cap bounds the cost.

## Consequences

A question with an image costs more input tokens once (roughly a thousand for a large photo), and a follow-up about it relies on the earlier answer. The model in `OpenAIChatModel` must accept images; one that does not answers with the usual failure message.
An album claimed while an answer is being saved makes that save retry the model call once. Only the first image of an album is answered, and if updates of an album arrive out of order, "first" is the first to reach the webhook.
Voice, video, stickers and other files stay unanswered. Revisit if the reader wants follow-ups about the same image, albums as a whole, or images from the collected posts.

## Updates

<!-- Append dated notes only (YYYY-MM-DD: note). Never rewrite the sections above after acceptance. -->
