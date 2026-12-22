using Athar.Tests;

CoreTests.Register();
ViewModelTests.Register();
return T.Run(args.FirstOrDefault());
