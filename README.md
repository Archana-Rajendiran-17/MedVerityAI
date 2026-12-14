# MedVerity AI

MedVerity AI is an ASP.NET Core medical document intelligence application.

## Local development

```powershell
cd backend
dotnet run
```

Open `http://localhost:5000`.

## Deployment note

The Vercel configuration serves the static UI from `backend/wwwroot`. The ASP.NET API and local services require a .NET-compatible hosting platform. Before public deployment, provide a hosted API URL and Azure OpenAI/Tesseract configuration through environment variables.
