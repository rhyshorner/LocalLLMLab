# Glossary

| Term | Plain-English meaning |
|---|---|
| Artificial intelligence | Systems performing tasks associated with intelligence, such as pattern recognition or language generation. |
| Machine learning | Learning behaviour from data rather than explicitly programming every rule. |
| Large language model | A learned model that predicts/generates language tokens; fluency does not guarantee facts. |
| Neural network | Layers of numerical operations with learned parameters transforming inputs into outputs. |
| Transformer | A neural network architecture using attention to relate tokens to one another. |
| Parameters and model weights | Learned numbers controlling model transformations; weight files store these numbers and related information. 1B means about one billion parameters. |
| Training versus inference | Training adjusts parameters using data; inference runs an already trained model on new input. This project focuses on inference. |
| Tokenisation | Splitting text into model-specific units mapped to IDs. A word can contain several tokens. |
| Context window | Token budget for a request, including input and output; advertised maxima may exceed practical memory limits. |
| Quantisation | Lower-precision numerical representation reducing storage and often memory, potentially changing speed and quality. Four-bit weights do not imply four-bit total memory use. |
| Sampling | Selecting the next token from a probability distribution, often after filtering/scaling. |
| Temperature | Controls probability concentration: lower positive values favour likely tokens. Zero handling depends on the engine. |
| Top-k | Restricts sampling to the k most likely tokens. |
| Top-p | Restricts sampling to likely tokens whose cumulative probability reaches a threshold. Filter order affects behaviour. |
| Embeddings | Numerical vectors representing content for similarity tasks; similarity does not establish truth. |
| KV caching | Reusing attention keys and values for earlier tokens; memory grows with context and concurrent sequences. |
| Inference engine | Software loading weights and executing a model, such as llama.cpp; separate from the weights. |
| Hardware acceleration | Running suitable operations on devices such as GPUs with compatible software, drivers and memory. |
| Inference latency | Time for a defined event, such as request submission to first token; specify boundaries. |
| Throughput | Work per time, often tokens/second. Prompt processing and generation are distinct workloads. |
| Retrieval-augmented generation (RAG) | Retrieving material into the prompt before generation; does not retrain the model or guarantee correctness. |
| GGUF | Container for model tensors and metadata; engine support for the contained architecture is still required. |
| Backend | Hardware execution implementation, such as CPU or CUDA. |
| Checksum | Digest of bytes detecting changes; authenticity requires a trusted comparison source. |
| Loopback | Networking to the same host, commonly 127.0.0.1 or ::1; other local processes may access it. |
