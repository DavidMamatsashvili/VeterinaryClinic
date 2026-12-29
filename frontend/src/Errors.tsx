function Errors({ messages }: { messages: readonly string[] }) {
  if (messages.length === 0) return null

  return (
    <div role="alert">
      {messages.map((message) => (
        <p key={message}>{message}</p>
      ))}
    </div>
  )
}

export default Errors
