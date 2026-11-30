# SwapSoon

SwapSoon keeps track of household items that need replacing on a schedule but are easy to forget. If you have ever stood in front of the fridge wondering when you last changed the water filter, this is for you.

Typical items:

| Item                         | Replace every |
| ---------------------------- | ------------- |
| Fridge water filter          | 180 days      |
| Electric toothbrush heads    | 90 days       |
| Monthly contact lenses       | 30 days       |
| HVAC / furnace filter        | 90 days       |
| Smoke-detector batteries     | 365 days      |
| Razor blades                 | 14 days       |

SwapSoon is a small ASP.NET Core app with a single web page and a local SQLite database. There are no accounts, no cloud services and nothing to sign up for.

## Features

- **Add items** with a name, a replacement interval in days and the date you last replaced them.
- **Urgency list.** Items are sorted by urgency (overdue first, then due this week, then fine), then by next due date, then by name.
- **One-click "Replaced".** Marking an item as replaced sets its last-replaced date to today and adds an entry to its history log.
- **History and real intervals.** For each item you can see every replacement date and how often you actually replace it compared with the interval you set.
- **Calendar export.** Download an `.ics` file with the upcoming due dates and import it into any calendar app.

## How it works

### Urgency rules

An item's next due date is its last-replaced date plus its interval. The number of days until that date decides its urgency:

| Urgency           | Rule                                                  |
| ----------------- | ----------------------------------------------------- |
| **Overdue**       | The due date has passed.                              |
| **Due this week** | Due today or within the next 7 days (0–7 days left).  |
| **Fine**          | Due more than 7 days from now.                        |

"Today" comes from an injected `TimeProvider` using the server's local date, so the logic is deterministic in tests.

### Actual replacement interval

Every replacement is stored in the history log. Creating an item records its initial last-replaced date as the first entry, and each click on **Replaced** adds today's date. Marking an item as replaced more than once on the same day only records it once.

From the history SwapSoon works out how often you really replace the item:

1. Sort the replacement dates from oldest to newest.
2. Take the number of days between each pair of consecutive dates.
3. Average those gaps (rounded to one decimal place).
4. Subtract the interval you set to get the difference. A positive number means you replace it later than planned; a negative number means sooner.

For example, a toothbrush head with a 90-day interval replaced on 1 Jan, 10 Apr and 30 Jun has gaps of 99 and 81 days. The average is 90.0 days and the difference is 0.0, so you are right on schedule. At least two replacements are needed before an average can be calculated.

### Calendar export

The export contains one all-day event per item, titled "Replace *item name*", on its next due date. Overdue items are placed on today so they still show up. Each event's UID is tied to the item and its current due cycle, so importing the file again updates existing events instead of duplicating them, and the next cycle gets a new event.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

Nothing else is needed. SQLite is bundled through EF Core.

## Running the app

From the repository root:

```sh
dotnet run --project src/SwapSoon
```

Then open the URL printed in the console (by default <http://localhost:5078>). The page lets you add items, mark them as replaced, view their history, delete them and export the calendar.

### Where the data is stored

Data is kept in a SQLite file called `swapsoon.db`. The connection string in `src/SwapSoon/appsettings.json` uses a relative path, so the file is created in the app's working directory. With `dotnet run` that is the project folder, `src/SwapSoon/swapsoon.db`. Database migrations are applied automatically on startup.

To keep the database somewhere else, override the connection string, for example:

```sh
ConnectionStrings__Default="Data Source=/path/to/swapsoon.db" dotnet run --project src/SwapSoon
```

`*.db` files are git-ignored, so your data is never committed.

## Running the tests

```sh
dotnet test
```

The test project (`tests/SwapSoon.Tests`) contains:

- xUnit unit tests for the urgency rules, interval statistics and `.ics` serializer, using `FakeTimeProvider` for fixed dates.
- Integration tests for the HTTP API using `WebApplicationFactory` and an in-memory SQLite database.

## API overview

All JSON uses camelCase property names, dates are `yyyy-MM-dd` and urgency values are the strings `Overdue`, `DueThisWeek` and `Fine`.

| Method   | Path                              | Description                                                                 |
| -------- | --------------------------------- | --------------------------------------------------------------------------- |
| `GET`    | `/api/items`                      | List all items, sorted by urgency.                                          |
| `POST`   | `/api/items`                      | Create an item. Returns `201 Created`, or `400` with validation errors.     |
| `DELETE` | `/api/items/{id}`                 | Delete an item and its history. Returns `204`, or `404` if not found.       |
| `POST`   | `/api/items/{id}/replacements`    | Mark the item as replaced today. Returns the updated item.                  |
| `GET`    | `/api/items/{id}/history`         | Replacement dates (newest first) and interval statistics.                   |
| `GET`    | `/api/calendar.ics`               | Download upcoming due dates as `swapsoon.ics` (`text/calendar`).            |
| `GET`    | `/health`                         | Health check that returns `"ok"`.                                           |

Creating an item:

```http
POST /api/items
Content-Type: application/json

{ "name": "Fridge water filter", "intervalDays": 180, "lastReplacedOn": "2026-06-01" }
```

The name is required (up to 100 characters) and the interval must be between 1 and 3650 days.

An item in the list looks like this:

```json
{
  "id": 1,
  "name": "Fridge water filter",
  "intervalDays": 180,
  "lastReplacedOn": "2026-06-01",
  "nextDue": "2026-11-28",
  "daysUntilDue": -2,
  "urgency": "Overdue"
}
```

The history endpoint returns:

```json
{
  "itemId": 1,
  "name": "Fridge water filter",
  "replacedOn": ["2026-11-30", "2026-06-01"],
  "stats": {
    "setIntervalDays": 180,
    "replacementCount": 2,
    "averageActualDays": 182,
    "differenceDays": 2
  }
}
```

`averageActualDays` and `differenceDays` are `null` until there are at least two replacements.

## Importing the calendar file

Click **Export to calendar (.ics)** on the page, or download `/api/calendar.ics` directly, to get `swapsoon.ics`. Then:

- **Google Calendar:** on the web, open *Settings → Import & export → Import*, choose `swapsoon.ics`, pick a calendar and click *Import*.
- **Apple Calendar:** choose *File → Import…* and select `swapsoon.ics`, or double-click the file, then pick the calendar to add the events to.
- **Outlook:** in Outlook on the web or the new Outlook, go to *Calendar → Add calendar → Upload from file*. In classic Outlook for Windows, use *File → Open & Export → Import/Export* and choose *Import an iCalendar (.ics) or vCalendar file*.

The file is a one-off snapshot, not a live subscription. After marking items as replaced, export and import it again to bring the calendar up to date.
