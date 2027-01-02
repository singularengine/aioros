# Events

The event bus (`src/Aioros.Runtime/Events`).

3 criteria. Each has an identifier and exactly one test.

### EVENTS-01: A subscriber receives the events of its type in order

- **Given** a subscriber to one event type
- **When** events of several types are published
- **Then** it receives only its type, in publishing order.

### EVENTS-02: Every subscriber receives every event

- **Given** two subscribers to the same type
- **When** one event is published
- **Then** each of them receives it.

### EVENTS-03: A publish skips a subscription that ended meanwhile

- **Given** a publish that has taken the bus's subscribers while one of them stops reading (its cancellation fired, as every stream's does when the app stops) and completes its channel, and another subscriber that still reads
- **When** the publish reaches them
- **Then** it drops the event for the ended subscription and completes without an error, and the subscriber still reading receives the event; a publisher that ends a response (a live page's stream saying it closed as the app stops) never fails on it, where `ChannelClosedException` escaped the stream and Kestrel cut its response short ("the response ended prematurely", SSR-286).

*Precedent: `ChannelWriter.TryWrite`, which answers false rather than throwing once a channel is completed; found in a full run of the SSR suite, where SSR-286's live stream failed once as the development channel's subscription ended in the same instant.*
