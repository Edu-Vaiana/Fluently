# Project description
This app should help us manage translators and jobs they work on. 
It is currently a working proof of concept but it needs a bit of polishing and a couple of features. 
It should not take more than a few hours to complete. 
We prefer to see great quality of code rather than great number of features. Don't worry if you don't find the time to implement everything.
No backwards compatibility required, feel free to adjust the project in any way or use any library you wish.

# Requirements - API 
We do expect this app to grow in the future and your design choices should reflect that.

Your tasks are following (ordered by importance): 

- **Refactor the code so it is of production quality**
> * DO try to outline what you would consider a good architecture
> * DO consider adding folders, projects, interfaces, design patterns, whatever you see fit
> * we'd love to see code that is easy to read, extend and maintain
> * maybe next feature request will be to support creating jobs by more file types or assigning jobs via messaging

- **RESTful api design** 

- **Cover with tests**
> - DO NOT worry about code coverage, we want to see *how* you write tests, not that you can write many
> - DO cover the important parts first

- **Implement additional features [optional, for additional points]**
> - business rule: "only Certified translators can work on jobs"
> - implement endpoints that will allow to track (set and get) which translator works on what job

# Requirements - front end (if that is also your domain)
Create a super simple frontend. We would like to see a few components, a bit of data manipulation and a small state management. 
Our tools of choice are React (CRA) + Typescript but use what you prefer
- DO NOT bother with styling, the uglier the better
- DO NOT implement full functionality of the backend, pick a small part of the functionality
- maybe just allow to manage translators or visualize the job state

# Do not worry about
- all parts that are common functionality: https, authorization, logging, database location...
- implementing everything perfectly, rather do smaller scope well and we can discuss the rest in person

# Deliverables
Clone/fork to your repo and deliver as a link to your repo or share the `git-archive`. 
Commit to master, follow usual git culture. 
Please include a note regarding how to run.

# Added notes
## Project structure

The API hosts the HTTP endpoints, `TranslationManagement.Business` contains the
business models, rules and services, and `TranslationManagement.DAL` contains
the database context, migrations and demo data. The separate
`TranslationManagement.Web` project hosts the Blazor client. Test projects are
grouped under `Tests`.

## Note regarding how to run

Run the API and the separate Blazor web app in separate terminals:

```powershell
dotnet run --project TranslationManagement.Api
dotnet run --project TranslationManagement.Web
```

In development, the web app opens at `http://localhost:5251` and its HTTP client
uses the API at `http://localhost:5000/`. Configure `Api:BaseAddress` (including
the trailing slash) for other environments, for example with the environment
variable `Api__BaseAddress`. The home page links to the job and translator
listings; both require the API to be running.

### Optional demo data

The API applies the existing SQLite migrations on startup. To add fictional jobs
and translators for a demo, start the API with the Development profile and the
explicit option:

```powershell
dotnet run --project TranslationManagement.Api --launch-profile TranslationManagement.Api -- --DemoData:Enabled=true
```

In Visual Studio, add `--DemoData:Enabled=true` to the application arguments of
the API's `TranslationManagement.Api` launch profile for one run, then remove it.

Demo data is added only when both the jobs and translators tables are empty.
Existing records are never changed, and restarting the command does not create
duplicates. The option has no effect outside Development. The SQLite database
is local and is not included in the repository; its location is relative to the
API process's working directory.
