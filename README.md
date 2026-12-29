# Peppol Workspace

Review, validate and exchange UBL invoices and credit notes from a Windows desktop. Peppol Workspace uses Digiteal for delivery and runs Peppol BIS Billing validation locally through PHIVE. The desktop interface supports German, French and English.

![Peppol Workspace dashboard with synthetic activity in Test mode](docs/overview.png)

## What you can do

- Import XML files, inspect invoice data and compare suggested XML corrections. Approving a correction creates a separate copy for validation. Sending requires another confirmation.
- Review the actual recipient and embedded PDFs before sending. Track provider responses and export the original files, validation reports and delivery history.
- Receive documents through webhooks, mark invoices as processed and manage partner-specific delivery preferences.
- Use the public Peppol Directory for searches. The application checks delivery capabilities separately through the configured access point.

## Screenshots

These English-language previews use synthetic data. Select any screenshot to view it at full size.

| Send documents | Invoice preview |
|:---:|:---:|
| [![Imported UBL files and their delivery statuses](docs/screenshots/01-send-documents.png)](docs/screenshots/01-send-documents.png) | [![Invoice references, supplier, customer and line items](docs/screenshots/02-invoice-preview.png)](docs/screenshots/02-invoice-preview.png) |

| XML corrections | Delivery review |
|:---:|:---:|
| [![Original and proposed XML values side by side](docs/screenshots/03-xml-corrections.png)](docs/screenshots/03-xml-corrections.png) | [![Test recipient and original customer before confirmation](docs/screenshots/04-delivery-review.png)](docs/screenshots/04-delivery-review.png) |

| Document history | Archive in night mode |
|:---:|:---:|
| [![Timeline of import, validation and receipt events](docs/screenshots/05-document-history.png)](docs/screenshots/05-document-history.png) | [![Archive search filters and document statuses in night mode](docs/screenshots/06-archive-night.png)](docs/screenshots/06-archive-night.png) |

## Try the interface

On Windows x64, install the .NET SDK specified by [global.json](global.json). Run these commands from the repository root in PowerShell to render the English dashboard with demo data. This preview needs no database, account or running server.

```powershell
dotnet build Peppol.sln -c Release
New-Item -ItemType Directory -Force -Path work | Out-Null
dotnet src/Peppol.Desktop/bin/Release/net10.0-windows/Peppol.Desktop.dll --preview work/overview.png en Overview
```

## Run the checks

Install a Java 21 JDK, set `JAVA_HOME` and put Maven 3.9 on your PATH. After the .NET build, run

```powershell
mvn -f validation/pom.xml package
dotnet tests/Peppol.Tests/bin/Release/net10.0-windows/Peppol.Tests.dll work/test-results "$env:JAVA_HOME/bin/java.exe" "$PWD/validation/target/validator.jar" "$PWD/samples/TEST-Invoice.xml"
.\tests\Verify-ServerUpdate.ps1
```

The test host uses an in-memory database, simulated authentication and intercepted transports. The XML validator and PDF renderer run locally. The [samples](samples) contain synthetic data for offline checks. Keep real invoices, configuration, logs and evidence exports out of Git and public issues.

## Build and deploy

For a complete Windows x64 package, install Inno Setup 6 and run the [release script](scripts/Build-Release.ps1) from a clean checkout. Use a Temurin 21 JDK with its `NOTICE` file for the bundled validator.

```powershell
.\scripts\Build-Release.ps1 -JavaHome $env:JAVA_HOME -InnoCompiler 'C:\path\to\ISCC.exe'
```

The script runs the automated checks, publishes the desktop app, API and worker, verifies the published UI, and writes the installer, server ZIP and checksums to `outputs/`.

| Component | Purpose |
|---|---|
| [WPF desktop](src/Peppol.Desktop) | Review documents and manage delivery using Windows sign-in |
| [ASP.NET Core API](src/Peppol.Server) | Authorize users, store documents and accept Digiteal webhook notifications |
| [Windows worker](src/Peppol.Worker) | Process queued validation, delivery, notifications and incoming documents |
| [Java validator](validation) | Check invoices and credit notes using the bundled Peppol rules |

**Start in Test.** The default configuration has no approved login host, test participant or email recipient. Live delivery is locked. Follow the [administrator guide](docs/ADMINISTRATOR.md) to set up SQL Server, IIS, the worker and the desktop login policy. Verify your own Test registration and permissions before attempting a round trip. Test SMTP submissions can deliver real mail.

See the [user guide](docs/USER-GUIDE.md) for daily work and [third-party notices](docs/THIRD-PARTY-NOTICES.md) for dependency information.
