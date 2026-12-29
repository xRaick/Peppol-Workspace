# Third-party notices

Third-party components retain their own licenses. Build-time dependency versions are pinned in the .NET project files and `validation/pom.xml`. The release includes dependency inventories and available upstream license files; retain those files when redistributing.

| Component | License / upstream |
|---|---|
| .NET runtime, ASP.NET Core, WPF, Entity Framework Core and Microsoft extensions | MIT and component notices — https://github.com/dotnet/runtime and https://github.com/dotnet/aspnetcore |
| MailKit and MimeKit | MIT — https://github.com/jstedfast/MailKit and https://github.com/jstedfast/MimeKit |
| System.DirectoryServices.AccountManagement | .NET runtime MIT component notices — https://github.com/dotnet/runtime/tree/main/src/libraries/System.DirectoryServices.AccountManagement |
| PDFsharp **6.2.2** | MIT — https://github.com/empira/PDFsharp/tree/v6.2.2; newer 6.5+ releases use different terms and are not included |
| PHIVE, PHIVE rules, Helger libraries | Apache-2.0 and bundled notices — https://github.com/phax/phive and https://github.com/phax/phive-rules |
| Peppol validation artifacts and UBL schemas | Respective OpenPeppol, CEN and OASIS copyright/license notices carried in the dependency artifacts |
| Saxon-HE | MPL-2.0 — https://github.com/Saxonica/Saxon-HE ; exact 12.10 source/artifacts: https://repo.maven.apache.org/maven2/net/sf/saxon/Saxon-HE/12.10/ |
| Eclipse Temurin Java 21 runtime | GPL-2.0 with Classpath Exception and OpenJDK notices; bundled `runtime/legal`, JAVA-NOTICE.txt and JAVA-RELEASE.txt — https://adoptium.net/temurin/releases/?version=21 |
| JAXB runtime | Eclipse Distribution License / Eclipse Public License as specified in its bundled artifacts — https://github.com/eclipse-ee4j/jaxb-ri |
| SLF4J | MIT — https://www.slf4j.org/ |
| Inno Setup | Upstream license; installer build tool — https://jrsoftware.org/files/is/license.txt |

The installer includes the application runtime, not the Inno compiler. SQL Server Express and the IIS Hosting Bundle are installed separately under their respective Microsoft terms. No Digiteal account entitlement or paid service subscription is included.

The Java dependencies are distributed without modifications to their source. Corresponding open-source artifacts and sources are available using the coordinates in the included Maven dependency inventory from https://repo.maven.apache.org/maven2/. Keep the Java runtime legal directory and third-party notices alongside the deployed validator.
