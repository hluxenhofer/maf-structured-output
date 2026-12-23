using Aspire.Hosting.Foundry;

var builder = DistributedApplication.CreateBuilder(args);

var existingResourceGroup = builder.AddParameter("ResourceGroup");
var existingFoundry = builder.AddParameter("AIFoundryName");

var foundry = builder.AddFoundry("foundry")
       .AsExisting(existingFoundry, existingResourceGroup);
var chat = foundry.AddDeployment("gpt-5-5", FoundryModel.OpenAI.Gpt55);

var aguiServer = builder.AddDotnetProject("AGUIServer", "../MAF.StructuredOutput.AGUIServer/MAF.StructuredOutput.AGUIServer.csproj")
    .WithReference(chat)
    .WaitFor(chat);

builder.AddNextJsApp("copilotkit", "../MAF.StructuredOutput.CopilotKit")
    .WithEnvironment("AGENT_URL", aguiServer.GetEndpoint("https"))
    .WaitFor(aguiServer);

builder.Build().Run();
