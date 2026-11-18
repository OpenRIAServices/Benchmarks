using BenchmarkDotNet.Running;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Threading;

namespace ClientBenchmarks
{
    internal class Program
    {
        //[STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0 && args[0].Contains("profile"))
            {
                var e2e = new E2Ebenchmarks();
                e2e.NumEntities = 50_000;
                e2e.DomainClient = DomainClientType.HttpMessagePack;
                e2e.BufferSizeKB = 64;
                e2e.MinBufferSizeKB = 1;
                e2e.GlobalSetup();
                e2e.GetCititesReuseContext().GetAwaiter().GetResult();

                var es = new EntitySetBenchmarks();
                es.NumEntities = 50_000;
                es.GlobalSetup();

                var b = new EntityRefBenchmarks();
                b.NumEntities = 50_000;

                var load = new LoadBenchmarks();
                load.NumEntities = 50_000;
                load.GlobalSetup();

                Console.WriteLine("Warmup ..");
                es.Add();
                //es.AddAndDetach();
                //es.AddAndRemove();
                //es.Attach();
                //es.AttachAndDetach();
                //es.AttachAndModify();
                //es.AttachAndRemove();
                es.EntityCollection_Add();

                //b.LookupExisting_CompositeKey();
                //b.LookupExisting_StringKey();
                //b.MissingLookupExisting_StringKey();
                //b.MissingKeyLookup_CompositeKey();
                //b.ForeignKeyChange_StringKey();

                load.LoadEntities();
                load.LoadAndMergeEntities();
                load.LoadAndRefreshEntities();

                Console.WriteLine("Sleeping");
                Thread.Sleep(5000);

                es = new EntitySetBenchmarks();
                es.NumEntities = 50_000;
                es.GlobalSetup();

                for (int i = 0; i < 10; ++i)
                {
                    e2e.GetCititesUniqueContext().GetAwaiter().GetResult();

                    //b.LookupExisting_CompositeKey();
                    //b.LookupExisting_StringKey();
                    //b.MissingLookupExisting_StringKey();
                    //b.MissingKeyLookup_CompositeKey();
                    //b.ForeignKeyChange_StringKey();

                    //es.Load();
                    //es.Add();
                    //es.AddAndDetach();
                    //es.AddAndRemove();
                    //es.Attach();
                    //es.AttachAndDetach();
                    //es.AttachAndModify();
                    ////es.AttachAndRemove();
                    //es.EntityCollection_Add();

                    //load.GlobalSetup();

                    //load.LoadEntities();
                    //load.LoadAndMergeEntities();
                    ////load.LoadAndRefreshEntities();
                }

                Console.WriteLine("Done..");
                Thread.Sleep(5000);
                return;
                //Task.Run(() => RunBenchmarksAsyncParallel()).Wait();

                //Task.Run(() => RunPipelined()).Wait();
                //Console.WriteLine("PAUSE");
                //Console.ReadLine();
                //return;

                //const int num = 1;
                //for (int i = 0; i < 1; ++i)
                //{
                //    var a = new LoadBenchmarks();
                //    a.NumEntities = num;
                //    a.LoadEntities();
                //    a.LoadAndRefreshEntities();
                //    a.LoadAndMergeEntities();

                //    var s = new ChangeSetBenchmarks();
                //    s.NumEntities = num;
                //    s.SubmitAdded();

                //    var es = new EntitySetBenchmarks();
                //    es.NumEntities = num;
                //es.Add();
                //es.AddAndDetach();
                //es.AddAndRemove();
                //es.Attach();
                //es.AttachAndDetach();
                //es.AttachAndModify();
                //es.AttachAndRemove();
                //}
            }
            else
            {
                //BenchmarkRunner.Run<MemCopyBenchmarks>(null, args);
                //BenchmarkRunner.Run<EntitySetBenchmarks>();
                //BenchmarkRunner.Run<LoadBenchmarks>();
                //BenchmarkRunner.Run<E2Ebenchmarks>();
                //BenchmarkRunner.Run<EntityBenchmarks>();
                //BenchmarkRunner.Run<EntityRefBenchmarks>();
                //BenchmarkRunner.Run<EntitySetBenchmarks>();
                //BenchmarkRunner.Run<ChangeSetBenchmarks>();

                BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
            }

        }

        private static async Task RunBenchmarksAsyncParallel()
        {
            var b = new E2Ebenchmarks();
            b.DomainClient = DomainClientType.HttpBinary;
            b.GlobalSetup();

            await b.GetCititesReuseContext();

            var sw = Stopwatch.StartNew();
            await b.RunBenchmarksAsyncParallel(100, 2);

            Console.WriteLine("RunBenchmarksAsyncParallel elapsed time is {0}", sw.Elapsed);

        }
        private static async Task RunPipelined()
        {
            var b = new E2Ebenchmarks();
            b.NumEntities = 10;
            b.DomainClient = DomainClientType.HttpBinary;
            b.GlobalSetup();

            await b.GetCititesReuseContext();

            Console.WriteLine("PRESS KEY TO START");
            Console.ReadLine();

            var sw = Stopwatch.StartNew();

            await b.PipelinedLoadAsync(5000, 20);

            Console.WriteLine("RunPipelined elapsed time is {0} for 2 ", sw.Elapsed);


            sw = Stopwatch.StartNew();

            await b.PipelinedLoadAsync(5000, 50);

            Console.WriteLine("RunPipelined elapsed time is {0} for 4 ", sw.Elapsed);

            sw = Stopwatch.StartNew();

            await b.PipelinedLoadAsync(5000, 100);

            Console.WriteLine("RunPipelined elapsed time is {0} for 4 ", sw.Elapsed);
        }
    }
}
