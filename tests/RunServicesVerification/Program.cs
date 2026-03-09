using RunServicesVerification;

await RelayVerification.RunAsync();
PublicationVerification.Run();
RuntimeBundleVerification.Run();
await ApprovalAndMediaVerification.RunAsync();
await GmOpsBoardVerification.RunAsync();
CompatibilityVerification.Run();

Console.WriteLine("run-services verification passed");
