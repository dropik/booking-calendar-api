# Booking Calendar API
RESTful web service for booking calendar app.

## What for?
It serves for connecting together all of the endpoints involved in this app:
the web app itself on the client side, Iperbooking for retrieving booking and guests data,
MySQL database with room and color assignments,
Police web service for publishing arrived people data, ISTAT web service for similar data publishing purpose.

## How to run?
You need the .NET 10 SDK and a MySQL 8 server.

1. Set the user secrets, in the `BookingCalendarApi` folder:
```
dotnet user-secrets set "DB:ConnectionString" "Server=<mysql-server-address>; Database=<database-name>; Uid=<username>; Pwd=<password>"
dotnet user-secrets set "JWT:Key" "<your JWT key, at least 32 characters>"
dotnet user-secrets set "JWT:Issuer" "<your JWT issuer>"
dotnet user-secrets set "MasterPassword" "<password for master account>"
```
2. Create or update the database, in the root folder. The tools read the connection string from the environment:
```
dotnet tool restore
$env:DB__ConnectionString = "<the same connection string>"
dotnet ef database update --project BookingCalendarApi.Repository.NETCore
```
3. Run it:
```
dotnet run --project BookingCalendarApi
```

### Settings

The API does not start when one of these is missing or invalid.

| Setting | Meaning |
|---|---|
| `DB:ConnectionString` | MySQL connection string, secret |
| `JWT:Key` | Key signing the access tokens, at least 32 bytes, secret |
| `JWT:Issuer` | Issuer of the access tokens |
| `FrontendUrl` | Origin allowed by CORS |
| `ApiSettings:Environment` | `Production` sends data to the police and ISTAT, `Development` does not |

Any of them can be an environment variable, with `__` in place of `:`. On AWS `SSM_PARAMETER_PATH` tells where in the
Parameter Store the two secrets are, and `APP_COMMIT_SHA` which version `GET /health` reports. `MasterPassword` is needed
only for creating a new database.

### Changing the database

```
dotnet ef migrations add <Name> --project BookingCalendarApi.Repository.NETCore
```

### Further steps

 - You can work either with **Master** hotel or you can create your own directly in the database. If you want to work with 
your own structure, you can add a user for it by calling **POST api/v1/users** endpoint.

 - For actually utilizing the critical features of the API, the credentials for Iperbooking, Portale Alloggiati and ISTAT must be
provided. To configure those, from settings page in the app go to *Chiavi API* and configure all the required keys.

## Testing

### Unit tests

```
dotnet test tests/BookingCalendarApi.UnitTests
```

Services run against an in-memory `IRepository` that behaves like EF Core (changes are visible only after
`SaveChangesAsync`, ids are generated on save), external services are replaced with NSubstitute fakes and
Iperbooking with a stub `HttpMessageHandler`.

### Integration tests

```
dotnet test tests/BookingCalendarApi.IntegrationTests
```

The API is hosted in-process (`WebApplicationFactory`, environment `Testing`) on top of a real MySQL 8 database
created with the EF Core migrations. MySQL is started with Testcontainers, so Docker must be running; to use an
existing server instead set `TEST_MYSQL_CONNECTION_STRING` (e.g. `Server=localhost;Uid=root;Pwd=root`), every run
creates and drops its own database. The Alloggiati and C59 SOAP clients are substitutes and Iperbooking is served by
an in-process fake, so no external service is contacted.

### Coverage

Both commands above collect the coverage when `--collect:"XPlat Code Coverage" --results-directory TestResults` is added. This
joins the two, writes a report and fails below 95% of the lines or 90% of the branches, leaving out the generated code:

```
dotnet tool restore
.github/scripts/coverage.sh TestResults coverage
```

### Mutation testing

Tests are checked with mutation testing, i.e. by verifying that they fail when the code they cover is changed.

[Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/) mutates the code automatically; the run
fails when the mutation score drops below 80%:

```
dotnet tool restore
python3 stryker/run.py unit-services
python3 stryker/run.py unit-models
python3 stryker/run.py integration-host          # slow, uses the integration tests
python3 stryker/run.py integration-repository    # slow, uses the integration tests
```

Only what the commits since the last run can affect is repeated: the files that changed, and those covered by a test file that
changed. This does not see a change in the code that a mutated file uses: add `--full` to repeat everything.

On Windows Stryker may pick the MSBuild of a Visual Studio that does not know .NET 10 and fail to analyze the projects: add
`--msbuild-path "C:/Program Files/dotnet/sdk/<version>/MSBuild.dll"`.

The HTML reports end up in `stryker/StrykerOutput`. Mutants that cannot be killed because they do not change the
behaviour are disabled in the code with a `// Stryker disable once <mutator> : <reason>` comment. The configurations
also skip what cannot hold behaviour: plain request/response models (only their logic is mutated), swaps between
`First()` and `FirstOrDefault()` (used only on sequences that cannot be empty) and code only reachable through other
test suites (e.g. the host plumbing is mutated with the integration tests).

On top of that, `tests/mutation-checks` contains hand written mutations of the production code together with the
tests that must catch them. The script applies each mutation to a copy of the repository and checks that it makes a
test fail, and that every test fails for at least one mutation, so no test is kept that never proved it can fail:

```
python3 tests/mutation-checks/run.py --workers 4 tests/mutation-checks/unit/*.json tests/mutation-checks/integration/*.json
```

Add `--since <commit>` to run only the mutations that the changes since that commit can affect.

When a change makes a mutation no longer apply, the script says so: update the mutation to the new code.

GitHub Actions does the same: a pull request repeats only what it can affect, starting from the results of `master`, and every
Monday everything is repeated.

### SOAP messages

`tests/BookingCalendarApi.IntegrationTests/SoapMessages` holds the requests that the police and ISTAT clients put on the
wire. After a deliberate change, record them again by running `SoapMessagesTests` with `UPDATE_SOAP_MESSAGES=1` and review
the difference: these services have no test environment to try it on.

To refresh a client, replace `service.wsdl` in its folder under `BookingCalendarApi/Connected Services` with the current one
of the service and generate it again, from the `BookingCalendarApi` folder:

```
dotnet tool restore
dotnet svcutil --update "Connected Services/C59Service"
```

The tool also replaces packages in `BookingCalendarApi.csproj`: discard that change.

The generated code must not be edited: addresses and transport security are set in `BookingCalendarApi/Clients/ServiceEndpoints.cs`.

### Behaviour of the external services

The services of the police, ISTAT and Iperbooking are never called from a development machine or by the tests. How they
behave is learned from production: the backend writes one `Service call` line to its log for each call, with the duration,
the outcome and a summary of the answer. The fakes used by the tests should follow what is found there.

A summary has the fields of the answer, how many times each appears and in which format, for example
`"guests[].birthDate":{"'99999999'":3,"null":1}`. It has no data of the guests: only a few codes and the error messages of
the police and ISTAT are written as they are, without the values that were sent. Before adding a field to those in
`ResponseSummary.cs`, make sure that it can not contain personal data.

To read them in CloudWatch Logs Insights:

```
filter @message like /Service call/
| parse @message '"Service":"*","Operation":"*","Milliseconds":*,' as service, operation, ms
| stats count(*), pct(ms, 50), pct(ms, 95), max(ms) by service, operation
```

## Delivery

There is one long-lived branch, `master`. Work on short-lived branches and merge them with a pull request, once its checks
pass.

| Event | What happens |
| --- | --- |
| pull request | unit and integration tests with their coverage, Terraform checks, Trivy, build of the package, mutation testing of what changed (`ci.yml`) |
| merge to `master` | the same, then the package is published and deployed to dev (`deploy.yml`); the mutation testing runs by itself, and no deploy waits for it (`mutation.yml`) |
| tag `v*` | the package of that commit is deployed to prod, without building it again (`release.yml`) |
| every Monday | all the mutation testing (`mutation.yml`), Trivy on `master` and on the latest release (`trivy.yml`) |

A deploy migrates the database, applies the Terraform code in `terraform` ([documentation](terraform/README.md)) and checks
that the new version is healthy. It never calls the services of the police, ISTAT and Iperbooking. The database is migrated
while the previous version still runs, and an older version can be deployed again, so migrations must only add to it.

To release a version, add its changes to the changelog below, merge them, then tag the commit of `master`:

```
git tag v1.7.0
git push origin v1.7.0
```

To go back to an older version, open its *Release* run in the Actions tab and re-run the *Deploy to prod* job. GitHub allows
that for 30 days. After that, start the *Release* workflow by hand, choosing the tag of the version instead of `master`.

The repository is public, and so are the logs of the workflows. They hide the accounts, the database and the output of
Terraform, which is kept in a private bucket. Do not print any of that in a new step.

## Changelog

### v1.7.0
- Migrated to .NET 10 and EF Core 10, removed support for .NET Framework.
- Settings are validated at startup and can be given as environment variables.
- Added health endpoint.
- Refreshed the web service clients of the police and ISTAT.
- A guest without a valid birth date is reported by name when sending data to the police.
- Unexpected errors are logged.
- Deployed by a pipeline to separate development and production accounts, managed with Terraform.
- Calls to the external services are logged with their duration, outcome and format of the answer, without personal data.
- Added automated tests.
- Added the colour of the structure, from which the app makes its palette.
- Bookings can be searched also by the name of their guests.
- The guests of a stay come with their sex, citizenship and document.
- Added a preview of the data for the police: each record as it is sent, and the guests that are left out with the reason.
- When the police refuses some records, the answer tells which ones. Nothing is sent when the data changed after the preview.
- The issuer of a foreign document sent to the police is its country. An Italian or any other place with a similar name was sent when Iperbooking had the town.

### v1.6.2
- Configured stage selection in AWS environment.

### v1.6.1
- Added support for hosting on AWS Lambda.

### v1.6.0
- Added support for .NET Framework 4.
- Introduced JWT authentication and role based authorization (only admin supported for now).
- Introduced structure which contains all its API secrets.
- Separating data at repository level which belongs to the structrue of the current user.
- Placed user related and structure data into single /users/current endpoint.
- Removed the concept of session.
- Collapsed assignments into single resource.
- Fixed collision detection.

#### *Versions skipped up to 1.6 to sync with frontend*

### v1.2.8
- Added wether deposit is made with a bank transfer to booking response.

### v1.2.7
- Added deposit information to booking response.

### v1.2.6
- ISTAT data must be fetched first and then reuploaded, so that eventual changes could be consumed.
- Better validation and grouping of ISTAT data before send.

### v1.2.5
- Adjusted some specific nations that are missing in ISTAT documentaion, and other nation description typos.
- Added Pakistan nation.

### v1.2.4
- Reversed ISTAT nation descriptions as of version 1.2.1.

### v1.2.3
- Restored original Germany and USA country names, as it was giving errors in ISTAT.

### v1.2.2
- Adjusted nation descriptions in seeding for better ISTAT compatibility.

### v1.2.1
- Added exception filter. More advanced status codes handling.
- Handling connection errors and given correct status code for that.
- Added entities configurations. Seeding data directly from configuration.

### v1.2.0
- Added base board information to tiles.
- Fixed minor bugs.

### v1.1.2
- Fixed correct tracked records order by record type.

### v1.1.1
- Fixed missing date specified field in ISTAT publication.

### v1.1.0
- Added ISTAT endpoint to send new ISTAT data and to get last published date.
- Fixed wrong police data row serialization.
- Added nation descriptions to nations table.
- Better police place of birth search by description.
- Fixed simultaneous context bound stuff on police data generation.
- Fixed taking bookings from following date when publishing to police.
