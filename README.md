# Onion Architecture With .net core webapi, EF Core and Angular UI(Angular Material), PostgreSQL
This is a project that will help you easily kickstart your .net core project with Onion architecture. The project contains .NET 10 as 
server side
with Angular UI using angular material and PostgreSQL as backend. EF Core code first approach is used with Generic Repository And Unit Of Work 
Pattern.
This sample project has all the UI related validation along with Server side logging, exception handling, authentication and athorization 
using JWT token handled.
Anybody using this project can skip all these areas in your project and will save lot of time.

## Prequisite
* Have a general idea about onion architecture. There are lot of materials in the internet regarding the same
* EF core code first approach
* Angular  6, Angular Material
* Have the latest .NET 10 SDK (10.0.100 is the minimum) installed in your machine. Servers need the latest .NET 10 runtime patch.

## Getting started
To get started with the project follow the below steps
### Server
On the main folder which has the solution file (Server/Demo.sln) file open the command prompt using CMD. Run the command **dotnet restore**. 
This will restore all the dependent nuget packages
#### Database
To create the database and necessary tables in postgresql go to **Migrations** folder open the command prompt using CMD. Run the command **dotnet ef database update**.
This will create the database and tables in your PostgreSQL server. The dotnet ef command is not installed by default.
If dotnet ef is not available run the command  **dotnet tool install --global dotnet-ef --version 10.0.16** to install it.
If you are using postgresql as a docker container run the command docker run  --name pg -p 5432:5432 -e POSTGRES_PASSWORD=password postgres 
#### Token signing key
The JWT signing key is not stored in the repository. Before running the API set the environment variable **AppSettings__TokenOptions__SecretKey** to a random value of at least 32 characters, using only letters, digits and symbols (no spaces or accented letters). The API refuses to start otherwise. Changing the key logs out all users.

This PowerShell command creates a random key and saves it for your Windows account. Open a new terminal afterwards.

    $b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Environment]::SetEnvironmentVariable('AppSettings__TokenOptions__SecretKey', [Convert]::ToBase64String($b), 'User')

### Run The Application
Once the above two steps are done to run the application run **dotnet run** from Demo.API project or if you are in Server folder run
**dotnet run --project Demo.API**
 
### UI
To run the UI application go into UI/DemoUI folder run the command **npm install** from command prompt which will download all necessary node_modules folder.
Run the command **ng serve** to run the angular UI application
Run the url : http://localhost:4200/ to open the UI application.
 
