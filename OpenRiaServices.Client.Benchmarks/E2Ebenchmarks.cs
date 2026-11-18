using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using OpenRiaServices.Client;
using Cities;

namespace ClientBenchmarks
{
    public enum DomainClientType
    {
        HttpBinary,
        HttpMessagePack
    }

    public enum HostType
    {
        AspNetCoreHttp,
        AspNetCoreHttps,
    }

    [MemoryDiagnoser]
    // [EtwProfiler]
    //[LegacyJitX86Job, RyuJitX64Job]
    // [ConcurrencyVisualizerProfiler]
    //[ShortRunJob]
    //[MediumRunJob]
    //[RyuJitX64Job]
    public class E2Ebenchmarks
    {
        Uri _clientUri = new Uri("http://localhost/Temporary_Listen_Addresses/Cities/Services/Citites.svc");
        CityDomainContext _ctx;

        [Params(/*100,*/ 50_000)]
        public int NumEntities { get; set; } = 500;

        //[Params(DomainClientType.WcfBinary, DomainClientType.HttpBinary)]
        [Params(DomainClientType.HttpBinary)]
        public DomainClientType DomainClient { get; set; }

        [Params(HostType.AspNetCoreHttp)]
        public HostType HostType { get; set; } = HostType.AspNetCoreHttp;


//        [Params(4, 64, 256)]
        public int BufferSizeKB { get; set; } = -1;

//        [Params(-1, 64)]
        public int MinBufferSizeKB { get; set; } = -1;

        [GlobalSetup]

        public void GlobalSetup()
        {
            switch (HostType)
            {
                case HostType.AspNetCoreHttp:
                    _clientUri = new Uri("http://localhost:5260");
                    break;
                case HostType.AspNetCoreHttps:
                    _clientUri = new Uri("https://localhost:7116/");
                    break;
                default:
                    throw new NotImplementedException();
            }

            var httpClientHandler = new System.Net.Http.HttpClientHandler();

            switch (DomainClient)
            {
                case DomainClientType.HttpBinary:
                    DomainContext.DomainClientFactory = new OpenRiaServices.Client.DomainClients.BinaryHttpDomainClientFactory(_clientUri, httpClientHandler)
                    {
                         
                    };
                    break;
                case DomainClientType.HttpMessagePack:
                    DomainContext.DomainClientFactory = new OpenRiaServices.Client.DomainClients.MessagePackHttpDomainClientFactory(_clientUri, (uri) => new HttpClient(httpClientHandler))
                    {
                        ResponsePipeReaderOptions = new System.IO.Pipelines.StreamPipeReaderOptions(bufferSize: (BufferSizeKB <= -1) ? -1 : BufferSizeKB * 1024, minimumReadSize: (MinBufferSizeKB <= 0) ? -1 : MinBufferSizeKB * 1024),
//                        BufferResponseContent = true,
                    };

                    break;

                default:
                    throw new NotImplementedException();
            }

            _ctx = new CityDomainContext();
        }

        //[Benchmark]
        public async Task<LoadResult<City>> GetCititesUniqueContext()
        {
            CityDomainContext ctx = new CityDomainContext();

            var query = ctx.GetCitiesQuery()
                .Take(NumEntities);

            return await ctx.LoadAsync(query).ConfigureAwait(false);
        }

        [Benchmark]
        public async Task<LoadResult<City>> GetCititesReuseContext()
        {
            var query = _ctx.GetCitiesQuery()
             .Take(NumEntities);

            return await _ctx.LoadAsync(query).ConfigureAwait(false);
        }

        //[Benchmark]
        public Task<InvokeResult<string>> InvokeAsync()
        {
            return _ctx.EchoAsync("a");
        }

        const int ParallelInvokeIterations = 400;

        //[Arguments(ParallelInvokeIterations, 1)]
        //[Arguments(ParallelInvokeIterations, 2)]
        //[Arguments(ParallelInvokeIterations, 4)]
        //[Benchmark(OperationsPerInvoke = ParallelInvokeIterations)]
        public async Task RunBenchmarksAsyncParallel(int total = 1000, int concurrent = 8)
        {
            int outer = total / concurrent;
            var tasks = new Task<LoadResult<City>>[concurrent];

            for (int i = 0; i < outer; ++i)
            {
                for (int j = 0; j < concurrent; ++j)
                    tasks[j] = GetCititesReuseContext();

                var results = await Task.WhenAll(tasks);
            }
        }

        const int PipeLineInvocations = 400;

        //[Arguments(PipeLineInvocations, 1)]
        //[Arguments(PipeLineInvocations, 2)]
        //[Arguments(PipeLineInvocations, 4)]
        //[Benchmark(OperationsPerInvoke = PipeLineInvocations)]
        public async Task PipelinedLoadAsync(int total = 10, int depth = 2)
        {
            var tasks = new Task[depth];

            // start loading
            for (int i = 0; i < tasks.Length; ++i)
                tasks[i] = GetCititesReuseContext();

            int current = 0;
            for (int i = tasks.Length; i < total; ++i)
            {
                await tasks[current];
                tasks[current] = GetCititesReuseContext();
                current = (current + 1) % depth;
            }

            // Finish loading the rest
            for (int i = 0; i < tasks.Length; ++i)
                await tasks[i];
        }

        //    [Benchmark]
        public async Task Submit()
        {
            CityDomainContext ctx = new CityDomainContext(_clientUri);
            foreach (var city in ChangeSetBenchmarks.CreateValidCities(NumEntities))
                ctx.Cities.Add(city);

            var res = await ctx.SubmitChangesAsync().ConfigureAwait(false);

            if (res.ChangeSet.AddedEntities.Count != NumEntities)
                throw new Exception("Operation should have completed");
        }
    }
}
